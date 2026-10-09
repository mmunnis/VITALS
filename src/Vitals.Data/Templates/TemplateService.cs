using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Core.Templates;
using Vitals.Data.Entities;

namespace Vitals.Data.Templates;

public sealed record NewTemplate(string Name, TemplateAppliesTo AppliesTo, string? Description, TemplateDefinition Definition);

public sealed record TemplateSummary(
    Guid Id,
    string Name,
    TemplateAppliesTo AppliesTo,
    string? Description,
    int CurrentVersion,
    bool IsArchived,
    DateTime UpdatedAt,
    string UpdatedBy);

/// <summary>A template with the definition of its current version.</summary>
public sealed record TemplateDetails(
    Guid Id,
    string Name,
    TemplateAppliesTo AppliesTo,
    string? Description,
    int CurrentVersion,
    bool IsArchived,
    DateTime UpdatedAt,
    string UpdatedBy,
    TemplateDefinition Definition);

public sealed record TemplateVersionDetails(Guid TemplateId, int Version, TemplateDefinition Definition, DateTime CreatedAt, string CreatedBy);

/// <summary>
/// Templates and their immutable versions (spec 4.2). Names are unique among non-archived templates, compared trimmed
/// and ignoring case. Definition errors use the template validator's paths (<c>fields[2].type</c>, <c>sections[0].key</c>).
/// </summary>
public sealed partial class TemplateService(VitalsDbContext db, TemplateDefinitionValidator validator, TimeProvider clock, ICurrentUser user)
{
    private const string MissingMessage = "This template does not exist.";

    /// <summary>What a template not yet published (version 0) answers where a published version is needed.</summary>
    public const string UnpublishedMessage = "This template isn't published yet.";

    /// <summary>Templates by name, for everyone: a template not yet published (version 0, a draft) isn't listed.</summary>
    public async Task<IReadOnlyList<TemplateSummary>> ListAsync(bool includeArchived = false, CancellationToken cancellationToken = default)
    {
        var query = db.Templates.AsNoTracking().Where(t => t.CurrentVersion > 0);
        if (!includeArchived)
        {
            query = query.Where(t => !t.IsArchived);
        }

        var rows = await query.ToListAsync(cancellationToken);
        return rows.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase).Select(ToSummary).ToList();
    }

    public async Task<OperationResult<TemplateDetails>> GetAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        var template = await db.Templates.AsNoTracking().SingleOrDefaultAsync(t => t.Id == templateId, cancellationToken);
        if (template is null)
        {
            return OperationResult<TemplateDetails>.NotFound(MissingMessage);
        }

        if (template.CurrentVersion == 0)
        {
            return OperationResult<TemplateDetails>.NotFound(UnpublishedMessage);
        }

        var version = await db.TemplateVersions
            .AsNoTracking()
            .SingleAsync(v => v.TemplateId == templateId && v.Version == template.CurrentVersion, cancellationToken);
        return OperationResult<TemplateDetails>.Ok(ToDetails(template, version.Definition));
    }

    public async Task<OperationResult<TemplateVersionDetails>> GetVersionAsync(Guid templateId, int version, CancellationToken cancellationToken = default)
    {
        var row = await db.TemplateVersions
            .AsNoTracking()
            .SingleOrDefaultAsync(v => v.TemplateId == templateId && v.Version == version, cancellationToken);
        return row is null
            ? OperationResult<TemplateVersionDetails>.NotFound("This template version does not exist.")
            : OperationResult<TemplateVersionDetails>.Ok(new TemplateVersionDetails(
                row.TemplateId,
                row.Version,
                TemplateDefinitionJson.Deserialize(row.Definition),
                row.CreatedAt,
                row.CreatedBy));
    }

    /// <summary>Creates a template and its version 1.</summary>
    public Task<OperationResult<TemplateDetails>> CreateAsync(NewTemplate input, CancellationToken cancellationToken = default) =>
        CreateWithIdAsync(input, Guid.CreateVersion7(), cancellationToken);

    /// <summary>
    /// Creates a template with the id <paramref name="id"/>, and its version 1, with the same checks as
    /// <see cref="CreateAsync"/>. Seeded templates have fixed ids (spec 7). An id that is taken is a Conflict.
    /// </summary>
    internal async Task<OperationResult<TemplateDetails>> CreateWithIdAsync(NewTemplate input, Guid id, CancellationToken cancellationToken = default)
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

        if (input.Definition is null)
        {
            errors.Add(new FieldError("definition", "Add a template definition."));
        }
        else
        {
            errors.AddRange(validator.Validate(input.Definition));
        }

        if (errors.Count > 0)
        {
            return OperationResult<TemplateDetails>.Invalid(errors);
        }

        if (await FindActiveNameAsync(name, cancellationToken) is { } taken)
        {
            return OperationResult<TemplateDetails>.Conflict($"A template named {taken} already exists.");
        }

        if (await db.Templates.AnyAsync(t => t.Id == id, cancellationToken))
        {
            return OperationResult<TemplateDetails>.Conflict("A template with this id already exists.");
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var by = UserStamp.Name(user);
        var json = TemplateDefinitionJson.Serialize(input.Definition!);
        var template = new TemplateEntity
        {
            Id = id,
            Name = name,
            AppliesTo = input.AppliesTo,
            Description = description,
            CurrentVersion = 1,
            CreatedAt = now,
            CreatedBy = by,
            UpdatedAt = now,
            UpdatedBy = by,
        };
        db.Templates.Add(template);
        db.TemplateVersions.Add(new TemplateVersionEntity
        {
            TemplateId = template.Id,
            Version = 1,
            Definition = json,
            CreatedAt = now,
            CreatedBy = by,
        });
        await db.SaveChangesAsync(cancellationToken);
        return OperationResult<TemplateDetails>.Ok(ToDetails(template, json));
    }

    /// <summary>
    /// Saves <paramref name="definition"/> as the next version. <paramref name="expectedVersion"/> is the version the
    /// administrator edited; if someone else saved since, the result is Conflict and nothing is written.
    /// A field may never change type from the one it had in any earlier version.
    /// </summary>
    public async Task<OperationResult<TemplateDetails>> SaveNewVersionAsync(
        Guid templateId,
        int expectedVersion,
        TemplateDefinition definition,
        CancellationToken cancellationToken = default)
    {
        if (definition is null)
        {
            return OperationResult<TemplateDetails>.Invalid("definition", "Add a template definition.");
        }

        var template = await db.Templates.SingleOrDefaultAsync(t => t.Id == templateId, cancellationToken);
        if (template is null)
        {
            return OperationResult<TemplateDetails>.NotFound(MissingMessage);
        }

        if (template.IsArchived)
        {
            return OperationResult<TemplateDetails>.Conflict("This template is archived, so it can't be changed.");
        }

        // A new template's first version comes only from its draft (admin 6b).
        if (template.CurrentVersion == 0)
        {
            return OperationResult<TemplateDetails>.Conflict($"{UnpublishedMessage} Publish its draft instead.");
        }

        if (template.CurrentVersion != expectedVersion)
        {
            return OperationResult<TemplateDetails>.Conflict(StaleMessage(template.CurrentVersion), template.CurrentVersion);
        }

        var earlier = await db.TemplateVersions
            .AsNoTracking()
            .Where(v => v.TemplateId == templateId)
            .Select(v => v.Definition)
            .ToListAsync(cancellationToken);
        var errors = validator.Validate(definition, earlier.Select(TemplateDefinitionJson.Deserialize).ToList());
        if (errors.Count > 0)
        {
            return OperationResult<TemplateDetails>.Invalid(errors);
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var by = UserStamp.Name(user);
        var json = TemplateDefinitionJson.Serialize(definition);
        var next = template.CurrentVersion + 1;
        db.TemplateVersions.Add(new TemplateVersionEntity
        {
            TemplateId = templateId,
            Version = next,
            Definition = json,
            CreatedAt = now,
            CreatedBy = by,
        });
        template.CurrentVersion = next;
        template.UpdatedAt = now;
        template.UpdatedBy = by;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // CurrentVersion is a concurrency token and (TemplateId, Version) is the key, so a rival save of the same
            // version fails here. Report it like a stale expectedVersion; anything else is a real error.
            db.ChangeTracker.Clear();
            var current = await db.Templates
                .AsNoTracking()
                .Where(t => t.Id == templateId)
                .Select(t => t.CurrentVersion)
                .SingleAsync(cancellationToken);
            if (current != expectedVersion)
            {
                return OperationResult<TemplateDetails>.Conflict(StaleMessage(current), current);
            }

            throw;
        }

        return OperationResult<TemplateDetails>.Ok(ToDetails(template, json));
    }

    /// <summary>
    /// Archives a template: it is no longer offered for new records, and it can't be changed until it is restored. Records
    /// that use it keep working, on their versions (the admin screens spec 4.2). Archiving twice is fine.
    /// </summary>
    public async Task<OperationResult<TemplateSummary>> ArchiveAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        var template = await db.Templates.SingleOrDefaultAsync(t => t.Id == templateId, cancellationToken);
        if (template is null)
        {
            return OperationResult<TemplateSummary>.NotFound(MissingMessage);
        }

        if (template.CurrentVersion == 0)
        {
            return OperationResult<TemplateSummary>.Conflict("This template isn't published yet, so there is nothing to archive. Discard its draft instead.");
        }

        if (!template.IsArchived)
        {

            template.IsArchived = true;
            template.UpdatedAt = clock.GetUtcNow().UtcDateTime;
            template.UpdatedBy = UserStamp.Name(user);
            db.Audit.Label(template, AuditAction.Archive);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                // CurrentVersion is a concurrency token: someone saved a new version since this template was read.
                db.ChangeTracker.Clear();
                return OperationResult<TemplateSummary>.Conflict("Someone else changed this template. Reload it and try again.");
            }
        }

        return OperationResult<TemplateSummary>.Ok(ToSummary(template));
    }

    /// <summary>Compared in memory: SQLite and SQL Server compare strings with different case rules.</summary>
    private async Task<string?> FindActiveNameAsync(string name, CancellationToken cancellationToken, Guid? except = null)
    {
        var names = await db.Templates.AsNoTracking().Where(t => !t.IsArchived && t.Id != except).Select(t => t.Name).ToListAsync(cancellationToken);
        return names.FirstOrDefault(n => string.Equals(n.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private static string StaleMessage(int currentVersion) =>
        $"Someone else saved version {currentVersion} of this template. Reload it and make your changes again.";

    private static TemplateSummary ToSummary(TemplateEntity t) =>
        new(t.Id, t.Name, t.AppliesTo, t.Description, t.CurrentVersion, t.IsArchived, t.UpdatedAt, t.UpdatedBy);

    private static TemplateDetails ToDetails(TemplateEntity t, string definitionJson) =>
        new(t.Id, t.Name, t.AppliesTo, t.Description, t.CurrentVersion, t.IsArchived, t.UpdatedAt, t.UpdatedBy, TemplateDefinitionJson.Deserialize(definitionJson));
}
