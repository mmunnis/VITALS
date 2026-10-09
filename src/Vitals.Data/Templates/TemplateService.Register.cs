using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Records;

namespace Vitals.Data.Templates;

/// <summary>How many active records use one version of a template.</summary>
public sealed record VersionCount(int Version, int Records);

/// <summary>A template's draft as the register mentions it: the version it starts from, who started it and who saved it last.</summary>
public sealed record TemplateDraftSummary(int BaseVersion, DateTime CreatedAt, string CreatedBy, DateTime UpdatedAt, string UpdatedBy);

/// <summary>
/// A template as the Templates register shows it (the admin screens spec 4.2): its current version (0 while nothing is
/// published) and who published it when, whether it is archived (and by whom, when), how many active records use each
/// version, newest first, and its draft, if it has one.
/// </summary>
public sealed record TemplateRegisterItem(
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
    IReadOnlyList<VersionCount> Records,
    TemplateDraftSummary? Draft);

/// <summary>The register: every template (archived ones on request), systems first, then by name; and the counts.</summary>
public sealed record TemplateRegister(IReadOnlyList<TemplateRegisterItem> Items, int Active, int Archived);

/// <summary>The system a component belongs to, as a record list shows it.</summary>
public sealed record OwningSystem(Guid Id, string Name, string? ClassCode);

/// <summary>A record made with a template, as its Records view lists it: what it is, its version and when it last changed.</summary>
public sealed record TemplateRecordItem(
    Guid Id,
    RecordKind Kind,
    string Name,
    string? ClassCode,
    string? OwnerName,
    OwningSystem? System,
    int TemplateVersion,
    DateTime UpdatedAt,
    string UpdatedBy);

/// <summary>
/// A page of the records made with a template, oldest version first, then by name; with how many active records use
/// it in all and how many are on an older version than the current one.
/// </summary>
public sealed record TemplateRecordsPage(IReadOnlyList<TemplateRecordItem> Items, int Total, int Page, int PageSize, int AllRecords, int OnOlderVersions, int CurrentVersion);

/// <summary>A template's name and description, which save at once and aren't versioned (the admin screens spec 4.6).</summary>
public sealed record TemplateDetailsChange(string? Name, string? Description);

public sealed partial class TemplateService
{
    public const int MaxPageSize = RecordService.MaxPageSize;

    private const string ArchivedMessage = "This template is archived. Restore it before changing it.";

    /// <summary>The Templates register (Administrators): active templates, and archived ones when asked.</summary>
    public async Task<TemplateRegister> RegisterAsync(bool includeArchived = false, CancellationToken cancellationToken = default)
    {
        var items = await RegisterItemsAsync(null, cancellationToken);
        return new TemplateRegister(
            items.Where(t => includeArchived || !t.IsArchived).ToList(),
            items.Count(t => !t.IsArchived),
            items.Count(t => t.IsArchived));
    }

    /// <summary>Every template as the register shows it, or only <paramref name="only"/>: systems' first, then by name.</summary>
    private async Task<List<TemplateRegisterItem>> RegisterItemsAsync(Guid? only, CancellationToken cancellationToken)
    {
        var templates = await db.Templates.AsNoTracking().Where(t => only == null || t.Id == only).ToListAsync(cancellationToken);
        var published = await db.TemplateVersions
            .AsNoTracking()
            .Where(v => only == null || v.TemplateId == only)
            .Select(v => new { v.TemplateId, v.Version, v.CreatedAt, v.CreatedBy })
            .ToListAsync(cancellationToken);
        var counts = await db.Records
            .AsNoTracking()
            .Where(r => !r.IsArchived && (only == null || r.TemplateId == only))
            .GroupBy(r => new { r.TemplateId, r.TemplateVersion })
            .Select(g => new { g.Key.TemplateId, g.Key.TemplateVersion, Count = g.Count() })
            .ToListAsync(cancellationToken);
        var drafts = await db.TemplateDrafts
            .AsNoTracking()
            .Where(d => only == null || d.TemplateId == only)
            .Select(d => new { d.TemplateId, Summary = new TemplateDraftSummary(d.BaseVersion, d.CreatedAt, d.CreatedBy, d.UpdatedAt, d.UpdatedBy) })
            .ToDictionaryAsync(d => d.TemplateId, d => d.Summary, cancellationToken);

        return templates
            .OrderBy(t => t.AppliesTo)
            .ThenBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .Select(t =>
            {
                var current = published.FirstOrDefault(v => v.TemplateId == t.Id && v.Version == t.CurrentVersion);
                return new TemplateRegisterItem(
                    t.Id,
                    t.Name,
                    t.AppliesTo,
                    t.Description,
                    t.CurrentVersion,
                    current?.CreatedAt,
                    current?.CreatedBy,
                    t.IsArchived,
                    t.IsArchived ? t.UpdatedAt : null,
                    t.IsArchived ? t.UpdatedBy : null,
                    counts.Where(c => c.TemplateId == t.Id).OrderByDescending(c => c.TemplateVersion).Select(c => new VersionCount(c.TemplateVersion, c.Count)).ToList(),
                    drafts.GetValueOrDefault(t.Id));
            })
            .ToList();
    }

    /// <summary>
    /// The active records made with a template (Administrators), oldest version first, then by name;
    /// <paramref name="olderThan"/> keeps only those on a version before it.
    /// </summary>
    public async Task<OperationResult<TemplateRecordsPage>> RecordsAsync(Guid templateId, int? olderThan, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var errors = new List<FieldError>();
        if (page < 1)
        {
            errors.Add(new FieldError("page", "Use a page number of 1 or more."));
        }

        if (pageSize is < 1 or > MaxPageSize)
        {
            errors.Add(new FieldError("pageSize", $"Use a page size from 1 to {MaxPageSize}."));
        }

        if (olderThan is < 1)
        {
            errors.Add(new FieldError("olderThan", "Use a version number of 1 or more."));
        }

        if (errors.Count > 0)
        {
            return OperationResult<TemplateRecordsPage>.Invalid(errors);
        }

        var template = await db.Templates.AsNoTracking().SingleOrDefaultAsync(t => t.Id == templateId, cancellationToken);
        if (template is null)
        {
            return OperationResult<TemplateRecordsPage>.NotFound(MissingMessage);
        }

        var rows = await db.Records
            .AsNoTracking()
            .Where(r => r.TemplateId == templateId && !r.IsArchived)
            .Select(r => new
            {
                r.Id,
                IsSystem = r is SystemRecord,
                r.Name,
                ClassCode = r is SystemRecord ? ((SystemRecord)r).ClassCode : null,
                r.OwnerName,
                SystemId = r is ComponentRecord ? ((ComponentRecord)r).SystemId : (Guid?)null,
                r.TemplateVersion,
                r.UpdatedAt,
                r.UpdatedBy,
            })
            .ToListAsync(cancellationToken);
        var systemIds = rows.Select(r => r.SystemId).OfType<Guid>().Distinct().ToList();
        var systems = await db.Records
            .OfType<SystemRecord>()
            .AsNoTracking()
            .Where(s => systemIds.Contains(s.Id))
            .Select(s => new OwningSystem(s.Id, s.Name, s.ClassCode))
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        var shown = rows
            .Where(r => olderThan is not { } version || r.TemplateVersion < version)
            .OrderBy(r => r.TemplateVersion)
            .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var items = shown
            .Skip((int)Math.Min((long)(page - 1) * pageSize, int.MaxValue))
            .Take(pageSize)
            .Select(r => new TemplateRecordItem(
                r.Id,
                r.IsSystem ? RecordKind.System : RecordKind.Component,
                r.Name,
                r.ClassCode,
                r.OwnerName,
                r.SystemId is { } systemId ? systems.GetValueOrDefault(systemId) : null,
                r.TemplateVersion,
                r.UpdatedAt,
                r.UpdatedBy))
            .ToList();
        return OperationResult<TemplateRecordsPage>.Ok(new TemplateRecordsPage(
            items,
            shown.Count,
            page,
            pageSize,
            rows.Count,
            rows.Count(r => r.TemplateVersion < template.CurrentVersion),
            template.CurrentVersion));
    }

    /// <summary>
    /// Changes a template's name and description, which aren't versioned: they save at once. The name stays unique among
    /// active templates; an archived template can't be changed until it is restored.
    /// </summary>
    public async Task<OperationResult<TemplateSummary>> ChangeDetailsAsync(Guid templateId, TemplateDetailsChange change, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(change);
        var name = change.Name?.Trim() ?? string.Empty;
        var description = string.IsNullOrWhiteSpace(change.Description) ? null : change.Description.Trim();
        var errors = new List<FieldError>();
        if (name.Length == 0)
        {
            errors.Add(new FieldError("name", "Enter a name."));
        }
        else if (name.Length > ColumnLengths.Name)
        {
            errors.Add(new FieldError("name", $"Use at most {ColumnLengths.Name} characters."));
        }

        if (description?.Length > ColumnLengths.Description)
        {
            errors.Add(new FieldError("description", $"Use at most {ColumnLengths.Description} characters."));
        }

        if (errors.Count > 0)
        {
            return OperationResult<TemplateSummary>.Invalid(errors);
        }

        var template = await db.Templates.SingleOrDefaultAsync(t => t.Id == templateId, cancellationToken);
        if (template is null)
        {
            return OperationResult<TemplateSummary>.NotFound(MissingMessage);
        }

        if (template.IsArchived)
        {
            return OperationResult<TemplateSummary>.Conflict(ArchivedMessage);
        }

        if (await FindActiveNameAsync(name, cancellationToken, except: templateId) is { } taken)
        {
            return OperationResult<TemplateSummary>.Invalid("name", NameTakenMessage(taken));
        }

        if (template.Name != name || template.Description != description)
        {
            template.Name = name;
            template.Description = description;
            template.UpdatedAt = clock.GetUtcNow().UtcDateTime;
            template.UpdatedBy = UserStamp.Name(user);
            if (await SaveTemplateAsync(cancellationToken) is { } conflict)
            {
                return conflict;
            }
        }

        return OperationResult<TemplateSummary>.Ok(ToSummary(template));
    }

    /// <summary>
    /// Restores an archived template: it is offered for new records again and can be changed. Its name must not be
    /// taken by an active template. Restoring an active template is fine.
    /// </summary>
    public async Task<OperationResult<TemplateSummary>> RestoreAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        var template = await db.Templates.SingleOrDefaultAsync(t => t.Id == templateId, cancellationToken);
        if (template is null)
        {
            return OperationResult<TemplateSummary>.NotFound(MissingMessage);
        }

        if (template.IsArchived)
        {
            if (await FindActiveNameAsync(template.Name, cancellationToken) is { } taken)
            {
                return OperationResult<TemplateSummary>.Conflict($"An active template is already called {taken}. Rename it first, then restore this one.");
            }

            template.IsArchived = false;
            template.UpdatedAt = clock.GetUtcNow().UtcDateTime;
            template.UpdatedBy = UserStamp.Name(user);
            db.Audit.Label(template, AuditAction.Restore);
            if (await SaveTemplateAsync(cancellationToken) is { } conflict)
            {
                return conflict;
            }
        }

        return OperationResult<TemplateSummary>.Ok(ToSummary(template));
    }

    private static string NameTakenMessage(string taken) => $"An active template is already called {taken}. Choose another name.";

    /// <summary>Saves a change to a template's row; null, or the conflict when someone published a version meanwhile.</summary>
    private async Task<OperationResult<TemplateSummary>?> SaveTemplateAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return null;
        }
        catch (DbUpdateConcurrencyException)
        {
            // CurrentVersion is a concurrency token: someone published a version since this template was read.
            db.ChangeTracker.Clear();
            return OperationResult<TemplateSummary>.Conflict("Someone else changed this template. Reload it and try again.");
        }
    }
}
