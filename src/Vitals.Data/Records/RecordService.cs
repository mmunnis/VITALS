using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Dashboard;
using Vitals.Data.Entities;
using Vitals.Data.Lookups;
using Vitals.Data.Reminders;
using Vitals.Data.Reviews;
using Vitals.Data.Templates;
using Vitals.Data.Validation;

namespace Vitals.Data.Records;

/// <summary>
/// Systems and components (spec 4.1, 4.3, 4.6). Every save runs one pipeline:
/// <list type="number">
/// <item>the columns are checked; lookup codes must be active for new values and are stored in the lookup's spelling;</item>
/// <item>a component's place in its system is checked (same system, at most two levels);</item>
/// <item>the document is normalized and validated by <see cref="DocumentProcessor"/> against a preloaded
/// <see cref="DbFieldValidationContext"/>; environments and link types inside it take the lookup's spelling;</item>
/// <item>the name must be unique among active siblings, compared trimmed and ignoring case;</item>
/// <item><c>NextReviewDue</c> is computed, and the record's <c>ExpiryWatches</c>, <c>FieldIndex</c>, <c>RecordContacts</c>
/// and <c>MissingFields</c> rows are rebuilt in the same SaveChanges as the record.</item>
/// </list>
/// Malformed input is Invalid with path-keyed errors and nothing is written. Empty required fields never block a save.
/// </summary>
public sealed partial class RecordService(
    VitalsDbContext db,
    FieldTypeRegistry registry,
    DocumentProcessor processor,
    RecordProjector projector,
    ReviewScheduleService reviewSchedule,
    TimeProvider clock,
    ICurrentUser user)
{
    private const string SystemMissingMessage = "This system does not exist.";

    public Task<OperationResult<RecordDetails>> CreateSystemAsync(RecordInput input, CancellationToken cancellationToken = default) =>
        CreateAsync(input, null, cancellationToken);

    public Task<OperationResult<RecordDetails>> CreateComponentAsync(Guid systemId, RecordInput input, CancellationToken cancellationToken = default) =>
        CreateAsync(input, systemId, cancellationToken);

    internal static RecordKind KindOf(RecordEntity record) => record is SystemRecord ? RecordKind.System : RecordKind.Component;

    private async Task<OperationResult<RecordDetails>> CreateAsync(RecordInput input, Guid? systemId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var kind = systemId is null ? RecordKind.System : RecordKind.Component;
        if (systemId is { } id)
        {
            var system = await db.Records
                .OfType<SystemRecord>()
                .AsNoTracking()
                .Where(s => s.Id == id)
                .Select(s => new { s.IsArchived })
                .SingleOrDefaultAsync(cancellationToken);
            if (system is null)
            {
                return OperationResult<RecordDetails>.NotFound(SystemMissingMessage);
            }

            if (system.IsArchived)
            {
                return OperationResult<RecordDetails>.Conflict("This system is archived. Restore it before adding components.");
            }
        }

        var template = await db.Templates.AsNoTracking().SingleOrDefaultAsync(t => t.Id == input.TemplateId, cancellationToken);
        if (template is null)
        {
            return OperationResult<RecordDetails>.Invalid("templateId", "Choose a template.");
        }

        if (template.AppliesTo != (kind == RecordKind.System ? TemplateAppliesTo.System : TemplateAppliesTo.Component))
        {
            return OperationResult<RecordDetails>.Invalid("templateId", kind == RecordKind.System
                ? "This template is for components. Choose a system template."
                : "This template is for systems. Choose a component template.");
        }

        // A template that starts as a draft has no version until its first is published (admin 6b).
        if (template.CurrentVersion == 0)
        {
            return OperationResult<RecordDetails>.Conflict($"{TemplateService.UnpublishedMessage} Choose another template.");
        }

        // Checked at save time: archiving a template can race with creating a record that uses it.
        if (template.IsArchived)
        {
            return OperationResult<RecordDetails>.Conflict("This template is archived. Choose another template.");
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var by = UserStamp.Name(user);
        RecordEntity record = systemId is { } parentSystemId
            ? new ComponentRecord { SystemId = parentSystemId, Name = string.Empty, CreatedBy = by, UpdatedBy = by }
            : new SystemRecord { Name = string.Empty, CreatedBy = by, UpdatedBy = by };
        record.TemplateId = template.Id;
        record.TemplateVersion = template.CurrentVersion;
        record.CreatedAt = now;
        record.UpdatedAt = now;

        if (await ApplyAsync(record, input, isNew: true, cancellationToken) is { } refused)
        {
            return refused;
        }

        db.Records.Add(record);
        await db.SaveChangesAsync(cancellationToken);
        return OperationResult<RecordDetails>.Ok(await DetailsAsync(record.Id, cancellationToken));
    }

    /// <summary>
    /// Checks <paramref name="input"/> against the record and copies it in, ready to save. Returns the refusal
    /// (Invalid or Conflict), or null when the record may be saved. Nothing is changed when it refuses.
    /// </summary>
    private async Task<OperationResult<RecordDetails>?> ApplyAsync(RecordEntity record, RecordInput input, bool isNew, CancellationToken cancellationToken)
    {
        var errors = new List<FieldError>();
        var columns = await ReadColumnsAsync(record, input, errors, cancellationToken);
        // A component's place changes only when the input says so; a new component starts directly under its system.
        var component = record as ComponentRecord;
        var placement = component is null
            ? null
            : input.Placement ?? (isNew ? new ComponentPlacement(null, 0) : new ComponentPlacement(component.ParentComponentId, component.SortOrder));
        if (component is not null
            && (isNew || input.Placement is not null)
            && await PlacementErrorAsync(component, placement!.ParentComponentId, isNew, PlacementParentPath, cancellationToken) is { } placementError)
        {
            errors.Add(placementError);
        }

        if (component is not null
            && (isNew || input.Placement is not null)
            && SortOrderError(placement!.SortOrder, PlacementSortOrderPath) is { } sortOrderError)
        {
            errors.Add(sortOrderError);
        }

        var definition = await DefinitionAsync(record.TemplateId, record.TemplateVersion, cancellationToken);
        var previous = isNew ? null : RecordDocument.FromJson(record.Document);
        var (processed, context) = await ProcessAsync(record, isNew, input.Document ?? new RecordDocument(), definition, previous, cancellationToken);
        errors.AddRange(processed.Errors);
        if (errors.Count > 0)
        {
            return OperationResult<RecordDetails>.Invalid(errors);
        }

        if (await NameTakenAsync(record, columns.Name, placement?.ParentComponentId, cancellationToken) is { } taken)
        {
            return OperationResult<RecordDetails>.Conflict(NameTakenMessage(record, taken));
        }

        record.Name = columns.Name;
        record.ShortDescription = columns.ShortDescription;
        record.Aliases = columns.Aliases;
        record.TypeCode = columns.TypeCode;
        record.OwnerName = columns.OwnerName;
        record.OwnerEmail = columns.OwnerEmail;
        if (record is SystemRecord system)
        {
            system.ClassCode = columns.ClassCode;
        }

        if (component is not null)
        {
            component.ParentComponentId = placement!.ParentComponentId;
            component.SortOrder = placement.SortOrder;
        }

        var cycles = await reviewSchedule.LoadCyclesAsync(cancellationToken);
        record.NextReviewDue = cycles.NextReviewDue(record, await reviewSchedule.SystemClassAsync(record, cancellationToken));
        await StoreDocumentAsync(record, processed.Document, definition, context, cancellationToken);
        return null;
    }

    private async Task<TemplateDefinition> DefinitionAsync(Guid templateId, int version, CancellationToken cancellationToken) =>
        TemplateDefinitionJson.Deserialize(await db.TemplateVersions
            .AsNoTracking()
            .Where(v => v.TemplateId == templateId && v.Version == version)
            .Select(v => v.Definition)
            .SingleAsync(cancellationToken));

    /// <summary>Normalizes and validates a document against a snapshot loaded for it.</summary>
    private async Task<(DocumentResult Result, DbFieldValidationContext Context)> ProcessAsync(
        RecordEntity record,
        bool isNew,
        RecordDocument incoming,
        TemplateDefinition definition,
        RecordDocument? previous,
        CancellationToken cancellationToken)
    {
        var context = await DbFieldValidationContext.CreateAsync(db, isNew ? null : record.Id, incoming, cancellationToken);
        return (processor.Process(incoming, definition, context, previous), context);
    }

    /// <summary>
    /// Stores a processed document and rebuilds the record's projection rows. The old rows are deleted and the new
    /// ones added through the change tracker, so they are written in the same SaveChanges (one transaction) as the record.
    /// A stored secret value whose secret is no longer in the document is deleted with them (spec 4.4), and so is the open
    /// reminder of a date that changed or went (sub-project 5b), closed by the person saving.
    /// </summary>
    private async Task StoreDocumentAsync(
        RecordEntity record,
        RecordDocument document,
        TemplateDefinition definition,
        DbFieldValidationContext context,
        CancellationToken cancellationToken)
    {
        LookupSpelling.Apply(document, definition, context);
        record.Document = document.ToJson();

        var systemId = record is ComponentRecord component ? component.SystemId : record.Id;
        db.ExpiryWatches.RemoveRange(await db.ExpiryWatches.Where(w => w.RecordId == record.Id).ToListAsync(cancellationToken));
        db.FieldIndex.RemoveRange(await db.FieldIndex.Where(f => f.RecordId == record.Id).ToListAsync(cancellationToken));
        var projection = projector.Project(document, definition);
        db.ExpiryWatches.AddRange(projection.WatchedDates.Select(w => ExpiryWatchEntity.Create(record.Id, systemId, w)));
        db.FieldIndex.AddRange(projection.IndexTerms.Select(t => FieldIndexEntity.Create(record.Id, systemId, t)));
        await DashboardRows.ReplaceAsync(db, record, systemId, projection, cancellationToken);
        await ReminderService.CloseForSaveAsync(db, record.Id, projection.WatchedDates, UserStamp.Name(user), clock.GetUtcNow().UtcDateTime, cancellationToken);

        var secrets = SecretSlots.Find(document, EffectiveLayout.Build(definition, document), registry).ToHashSet();
        var values = await db.SecretValues.Where(s => s.RecordId == record.Id).ToListAsync(cancellationToken);
        db.SecretValues.RemoveRange(values.Where(v => !secrets.Contains(new SecretSlot(v.FieldKey, v.ItemId))));
    }

    private sealed record RecordColumns(
        string Name,
        string? ShortDescription,
        List<string> Aliases,
        string? TypeCode,
        string? ClassCode,
        string? OwnerName,
        string? OwnerEmail);

    private async Task<RecordColumns> ReadColumnsAsync(RecordEntity record, RecordInput input, List<FieldError> errors, CancellationToken cancellationToken)
    {
        var name = input.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            errors.Add(new FieldError("name", "Enter a name."));
        }
        else if (name.Length > ColumnLengths.Name)
        {
            errors.Add(new FieldError("name", TooLong(ColumnLengths.Name)));
        }

        var shortDescription = Optional(input.ShortDescription, "shortDescription", ColumnLengths.ShortDescription, errors);
        var ownerName = Optional(input.OwnerName, "ownerName", ColumnLengths.Name, errors);
        var ownerEmail = Optional(input.OwnerEmail, "ownerEmail", ColumnLengths.Email, errors);
        if (ownerEmail is not null && ownerEmail.Length <= ColumnLengths.Email && !Validators.IsEmail(ownerEmail))
        {
            errors.Add(new FieldError("ownerEmail", "Enter a valid email address."));
        }

        var aliases = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < (input.Aliases?.Count ?? 0); i++)
        {
            var alias = input.Aliases![i]?.Trim();
            if (string.IsNullOrEmpty(alias) || seen.Contains(alias))
            {
                continue;
            }

            if (alias.Length > ColumnLengths.Name)
            {
                errors.Add(new FieldError(FieldPath.Root("aliases").Index(i), TooLong(ColumnLengths.Name)));
                continue;
            }

            if (aliases.Count == MaxAliases)
            {
                errors.Add(new FieldError("aliases", $"Use at most {MaxAliases} aliases."));
                break;
            }

            seen.Add(alias);
            aliases.Add(alias);
        }

        var lookups = await db.LookupValues
            .AsNoTracking()
            .Where(l => l.Category == LookupCategories.SystemType || l.Category == LookupCategories.SystemClass)
            .ToListAsync(cancellationToken);
        var typeCode = Code(lookups, LookupCategories.SystemType, "system type", input.TypeCode, record.TypeCode, required: record is SystemRecord, "typeCode", errors);
        var classCode = record is SystemRecord system
            ? Code(lookups, LookupCategories.SystemClass, "system class", input.ClassCode, system.ClassCode, required: true, "classCode", errors)
            : null;
        return new RecordColumns(name, shortDescription, aliases, typeCode, classCode, ownerName, ownerEmail);
    }

    /// <summary>
    /// A lookup code in the lookup's spelling. New values must be active codes; a code the record already holds stays
    /// valid when it has been deactivated since.
    /// </summary>
    private static string? Code(
        List<LookupValueEntity> lookups,
        string category,
        string noun,
        string? input,
        string? current,
        bool required,
        string path,
        List<FieldError> errors)
    {
        var code = input?.Trim();
        if (string.IsNullOrEmpty(code))
        {
            if (required)
            {
                errors.Add(new FieldError(path, $"Choose a {noun}."));
            }

            return null;
        }

        var match = lookups.FirstOrDefault(l => l.Category == category && string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            errors.Add(new FieldError(path, $"{code} is not a {noun}."));
            return null;
        }

        if (!match.IsActive && !string.Equals(match.Code, current, StringComparison.OrdinalIgnoreCase))
        {
            errors.Add(new FieldError(path, $"{match.Label} is no longer offered. Choose another {noun}."));
            return null;
        }

        return match.Code;
    }

    private static string? Optional(string? value, string path, int maxLength, List<FieldError> errors)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > maxLength)
        {
            errors.Add(new FieldError(path, TooLong(maxLength)));
        }

        return trimmed;
    }

    /// <summary>The most aliases a record can have.</summary>
    private const int MaxAliases = 50;

    private static string TooLong(int maxLength) => $"Use at most {maxLength} characters.";

    /// <summary>
    /// The stored name of an active sibling with the same name (trimmed, ignoring case), or null. Systems are siblings
    /// of every system; components of the components under the same parent. Compared in memory: SQLite and SQL Server
    /// compare strings with different case rules.
    /// </summary>
    private async Task<string?> NameTakenAsync(RecordEntity record, string name, Guid? parentComponentId, CancellationToken cancellationToken)
    {
        IQueryable<RecordEntity> siblings = record is ComponentRecord component
            ? db.Records.OfType<ComponentRecord>().Where(c => c.SystemId == component.SystemId && c.ParentComponentId == parentComponentId)
            : db.Records.OfType<SystemRecord>();
        var names = await siblings
            .AsNoTracking()
            .Where(r => !r.IsArchived && r.Id != record.Id)
            .Select(r => r.Name)
            .ToListAsync(cancellationToken);
        return names.FirstOrDefault(n => string.Equals(n.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private static string NameTakenMessage(RecordEntity record, string taken) => record is SystemRecord
        ? $"A system named {taken} already exists."
        : $"A component named {taken} already exists here.";
}
