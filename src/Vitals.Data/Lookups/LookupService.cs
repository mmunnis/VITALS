using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Reviews;

namespace Vitals.Data.Lookups;

/// <summary>One code in a lookup category, as administrators read and write it.</summary>
public sealed record LookupValue(
    string Code,
    string Label,
    int SortOrder = 0,
    bool IsActive = true,
    int? ReviewCycleDays = null,
    string? InverseLabel = null);

/// <summary>The values of a category (named by its stored spelling) with its version. Send the version back when replacing the category.</summary>
public sealed record LookupList(string Category, IReadOnlyList<LookupValue> Values, long Version);

/// <summary>
/// How much a value is used: <see cref="Uses"/> counts records for a type or a class (systems), records whose servers
/// name an environment, and links (and link fields) for a link type; <see cref="Records"/> counts the records. Archived
/// records count, as they keep a value from being deleted.
/// </summary>
public sealed record LookupUsage(string Code, int Uses, int Records);

/// <summary>An active system of a class, and what its next review is reckoned from: its last review, or when it was created.</summary>
public sealed record LookupClassReview(Guid SystemId, string Name, string ClassCode, DateOnly BasedOn, DateOnly NextReviewDue);

/// <summary>The last change to a list: when and by whom (no id when VITALS made it, at installation).</summary>
public sealed record LookupChange(DateTime At, Guid? ById, string ByName);

/// <summary>
/// What the Lookups page shows beside a list's values: how much each is used, the list's last change, and for system
/// classes the active systems' review facts, so the page can say which reviews a changed cycle moves.
/// </summary>
public sealed record LookupUsageResult(string Category, IReadOnlyList<LookupUsage> Values, LookupChange? LastChange, IReadOnlyList<LookupClassReview> Reviews);

/// <summary>
/// Administrator-edited reference data (spec 4.5). Codes are compared ignoring case (OrdinalIgnoreCase) everywhere,
/// so "production" and "Production" are the same code, and a code keeps the spelling it was created with.
/// </summary>
public sealed class LookupService(VitalsDbContext db, ReviewScheduleService reviewSchedule)
{
    public const int MinReviewCycleDays = 1;
    public const int MaxReviewCycleDays = 3650;

    private const string ChangedMessage = "Someone else changed these values. Reload them and try again.";

    public async Task<OperationResult<LookupList>> ListAsync(
        string category,
        bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        if (!LookupCategories.TryNormalize(category, out var canonical))
        {
            return OperationResult<LookupList>.NotFound(UnknownCategory(category));
        }

        // The version is read first: if a save lands in between, the next replace is refused instead of overwriting it.
        var version = await Versions.ReadAsync(db, Versions.Lookup(canonical), cancellationToken);
        return OperationResult<LookupList>.Ok(new LookupList(canonical, await LoadAsync(canonical, includeInactive, cancellationToken), version));
    }

    /// <summary>Finds a code, active or not. Null when the category or the code is unknown.</summary>
    public async Task<LookupValue?> FindAsync(string category, string? code, CancellationToken cancellationToken = default)
    {
        if (code is null || !LookupCategories.TryNormalize(category, out var canonical))
        {
            return null;
        }

        var values = await LoadAsync(canonical, includeInactive: true, cancellationToken);
        return values.FirstOrDefault(v => string.Equals(v.Code, code.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The class's review cycle, or null when the class is unknown or has none (callers then use the default cycle).</summary>
    public async Task<int?> GetReviewCycleDaysAsync(string? classCode, CancellationToken cancellationToken = default) =>
        classCode is null ? null : (await FindAsync(LookupCategories.SystemClass, classCode, cancellationToken))?.ReviewCycleDays;

    /// <summary>
    /// Replaces every value in a category. Codes missing from <paramref name="values"/> are deleted, unless they are
    /// in use (Conflict: deactivate them instead). <paramref name="expectedVersion"/> is the <see cref="LookupList.Version"/>
    /// the administrator edited; if the category changed since, the result is Conflict and nothing is written.
    /// Link types need an inverse label; other categories may not have one. When a class's review cycle changes, every
    /// record's NextReviewDue is recomputed right after the save (<see cref="ReviewScheduleService.RecomputeAllAsync"/>).
    /// </summary>
    public async Task<OperationResult<LookupList>> ReplaceCategoryAsync(
        string category,
        IReadOnlyList<LookupValue?> values,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (!LookupCategories.TryNormalize(category, out var canonical))
        {
            return OperationResult<LookupList>.NotFound(UnknownCategory(category));
        }

        var errors = new List<FieldError>();
        var cleaned = new List<LookupValue>();
        var codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < values.Count; i++)
        {
            var path = FieldPath.Root("values").Index(i);
            if (values[i] is not { } value)
            {
                errors.Add(new FieldError(path, "Expected a value."));
                continue;
            }

            var code = value.Code?.Trim() ?? string.Empty;
            var label = value.Label?.Trim() ?? string.Empty;
            if (code.Length == 0)
            {
                errors.Add(new FieldError(path.Property("code"), "Enter a code."));
            }
            else if (code.Length > ColumnLengths.Code)
            {
                errors.Add(new FieldError(path.Property("code"), $"Use at most {ColumnLengths.Code} characters."));
            }
            else if (!codes.Add(code))
            {
                errors.Add(new FieldError(path.Property("code"), "Two values share this code."));
            }

            if (label.Length == 0)
            {
                errors.Add(new FieldError(path.Property("label"), "Enter a label."));
            }
            else if (label.Length > ColumnLengths.Label)
            {
                errors.Add(new FieldError(path.Property("label"), $"Use at most {ColumnLengths.Label} characters."));
            }

            if (value.ReviewCycleDays is { } days)
            {
                if (canonical != LookupCategories.SystemClass)
                {
                    errors.Add(new FieldError(path.Property("reviewCycleDays"), "Only system classes have a review cycle."));
                }
                else if (days is < MinReviewCycleDays or > MaxReviewCycleDays)
                {
                    errors.Add(new FieldError(path.Property("reviewCycleDays"), $"Use a number of days from {MinReviewCycleDays} to {MaxReviewCycleDays}."));
                }
            }

            var inverseLabel = value.InverseLabel?.Trim();
            if (canonical == LookupCategories.LinkType)
            {
                if (string.IsNullOrEmpty(inverseLabel))
                {
                    errors.Add(new FieldError(path.Property("inverseLabel"), "Enter the label for the other end of the link."));
                }
                else if (inverseLabel.Length > ColumnLengths.Label)
                {
                    errors.Add(new FieldError(path.Property("inverseLabel"), $"Use at most {ColumnLengths.Label} characters."));
                }
            }
            else if (value.InverseLabel is not null)
            {
                errors.Add(new FieldError(path.Property("inverseLabel"), "Only link types have an inverse label."));
            }

            cleaned.Add(value with { Code = code, Label = label, InverseLabel = inverseLabel });
        }

        if (errors.Count > 0)
        {
            return OperationResult<LookupList>.Invalid(errors);
        }

        var versionName = Versions.Lookup(canonical);
        if (await Versions.CheckAsync(db, versionName, expectedVersion, cancellationToken) is not { } counter)
        {
            return OperationResult<LookupList>.Conflict(ChangedMessage, await Versions.ReadAsync(db, versionName, cancellationToken));
        }

        var existing = await db.LookupValues.Where(l => l.Category == canonical).ToListAsync(cancellationToken);
        var removed = existing.Where(row => !codes.Contains(row.Code)).ToList();
        if (removed.Count > 0)
        {
            var inUse = await CodesInUseAsync(canonical, cancellationToken);
            var blocked = removed
                .Where(row => inUse.Contains(row.Code))
                .OrderBy(row => row.Code, StringComparer.OrdinalIgnoreCase)
                .Select(row => string.Equals(row.Label, row.Code, StringComparison.OrdinalIgnoreCase) ? row.Code : $"{row.Label} ({row.Code})")
                .ToList();
            if (blocked.Count > 0)
            {
                return OperationResult<LookupList>.Conflict(InUseMessage(blocked));
            }
        }

        // Only a changed cycle on an existing class can move a due date: added classes and deleted ones are not in use.
        var cyclesChanged = false;
        foreach (var value in cleaned)
        {
            var row = existing.FirstOrDefault(r => string.Equals(r.Code, value.Code, StringComparison.OrdinalIgnoreCase));
            if (row is null)
            {
                db.LookupValues.Add(new LookupValueEntity
                {
                    Category = canonical,
                    Code = value.Code,
                    Label = value.Label,
                    SortOrder = value.SortOrder,
                    IsActive = value.IsActive,
                    ReviewCycleDays = value.ReviewCycleDays,
                    InverseLabel = value.InverseLabel,
                });
                continue;
            }

            cyclesChanged |= row.ReviewCycleDays != value.ReviewCycleDays;
            row.Label = value.Label;
            row.SortOrder = value.SortOrder;
            row.IsActive = value.IsActive;
            row.ReviewCycleDays = value.ReviewCycleDays;
            row.InverseLabel = value.InverseLabel;
        }

        db.LookupValues.RemoveRange(removed);
        Versions.Bump(db, counter);
        if (!await Versions.SaveAsync(db, versionName, expectedVersion, cancellationToken))
        {
            return OperationResult<LookupList>.Conflict(ChangedMessage, await Versions.ReadAsync(db, versionName, cancellationToken));
        }

        if (cyclesChanged)
        {
            // After the save, not in it: a collision with an editor's record save must not undo the administrator's change.
            // The recompute logs any system it could not update and never throws; it ignores the caller's token,
            // because the change it follows is already stored and must not be left half applied.
            await reviewSchedule.RecomputeAllAsync("a system class's review cycle changed", CancellationToken.None);
        }

        return OperationResult<LookupList>.Ok(new LookupList(canonical, await LoadAsync(canonical, includeInactive: true, cancellationToken), counter.Value));
    }

    /// <summary>How much each of the category's values is used, the category's last change, and for classes the systems' review facts.</summary>
    public async Task<OperationResult<LookupUsageResult>> UsageAsync(string category, CancellationToken cancellationToken = default)
    {
        if (!LookupCategories.TryNormalize(category, out var canonical))
        {
            return OperationResult<LookupUsageResult>.NotFound(UnknownCategory(category));
        }

        var rows = await db.LookupValues.AsNoTracking().Where(l => l.Category == canonical).ToListAsync(cancellationToken);
        var uses = await UsesAsync(canonical, cancellationToken);
        var values = rows
            .OrderBy(l => l.SortOrder)
            .ThenBy(l => l.Label, StringComparer.OrdinalIgnoreCase)
            .Select(l =>
            {
                var found = uses.Where(u => string.Equals(u.Code, l.Code, StringComparison.OrdinalIgnoreCase)).ToList();
                return new LookupUsage(l.Code, found.Count, found.Select(u => u.RecordId).Distinct().Count());
            })
            .ToList();

        var ids = rows.Select(r => r.Id.ToString()).ToList();
        var last = await db.AuditEvents
            .AsNoTracking()
            .Where(e => e.EntityType == Audit.AuditEntityTypes.LookupValue && ids.Contains(e.EntityId))
            .OrderByDescending(e => e.At)
            .ThenByDescending(e => e.Id)
            .Select(e => new LookupChange(e.At, e.UserId, e.UserName))
            .FirstOrDefaultAsync(cancellationToken);

        List<LookupClassReview> reviews = [];
        if (canonical == LookupCategories.SystemClass)
        {
            var systems = await db.Records.OfType<SystemRecord>()
                .AsNoTracking()
                .Where(s => !s.IsArchived && s.ClassCode != null)
                .Select(s => new { s.Id, s.Name, s.ClassCode, s.LastReviewedAt, s.CreatedAt, s.NextReviewDue })
                .ToListAsync(cancellationToken);
            reviews = systems
                .Select(s => new LookupClassReview(s.Id, s.Name, s.ClassCode!, DateOnly.FromDateTime(s.LastReviewedAt ?? s.CreatedAt), s.NextReviewDue))
                .OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        return OperationResult<LookupUsageResult>.Ok(new LookupUsageResult(canonical, values, last, reviews));
    }

    /// <summary>Each use of the category's codes, with the record it is on (as <see cref="CodesInUseAsync"/> finds them).</summary>
    private async Task<List<(string Code, Guid RecordId)>> UsesAsync(string category, CancellationToken cancellationToken)
    {
        var found = new List<(string Code, Guid RecordId)>();
        if (category == LookupCategories.SystemType)
        {
            found.AddRange((await db.Records.Where(r => r.TypeCode != null).Select(r => new { r.TypeCode, r.Id }).ToListAsync(cancellationToken)).Select(r => (r.TypeCode!, r.Id)));
        }
        else if (category == LookupCategories.SystemClass)
        {
            found.AddRange((await db.Records.OfType<SystemRecord>().Where(s => s.ClassCode != null).Select(s => new { s.ClassCode, s.Id }).ToListAsync(cancellationToken)).Select(s => (s.ClassCode!, s.Id)));
        }
        else if (category == LookupCategories.Environment)
        {
            found.AddRange((await db.FieldIndex.Where(f => f.TermKind == IndexTermKind.Environment).Select(f => new { f.Value, f.RecordId }).ToListAsync(cancellationToken)).Select(f => (f.Value, f.RecordId)));
        }
        else if (category == LookupCategories.LinkType)
        {
            found.AddRange((await db.RecordLinks.Select(l => new { l.LinkTypeCode, l.FromRecordId }).ToListAsync(cancellationToken)).Select(l => (l.LinkTypeCode, l.FromRecordId)));
            found.AddRange((await db.FieldIndex.Where(f => f.TermKind == IndexTermKind.LinkType).Select(f => new { f.Value, f.RecordId }).ToListAsync(cancellationToken)).Select(f => (f.Value, f.RecordId)));
        }

        return found;
    }

    private async Task<IReadOnlyList<LookupValue>> LoadAsync(string category, bool includeInactive, CancellationToken cancellationToken)
    {
        var query = db.LookupValues.AsNoTracking().Where(l => l.Category == category);
        if (!includeInactive)
        {
            query = query.Where(l => l.IsActive);
        }

        var rows = await query.ToListAsync(cancellationToken);
        return rows
            .OrderBy(l => l.SortOrder)
            .ThenBy(l => l.Label, StringComparer.OrdinalIgnoreCase)
            .Select(l => new LookupValue(l.Code, l.Label, l.SortOrder, l.IsActive, l.ReviewCycleDays, l.InverseLabel))
            .ToList();
    }

    /// <summary>
    /// Codes used anywhere, including by archived records (restoring them must not break). Environments and link types
    /// inside record documents are found through their FieldIndex terms; link types are also used by RecordLinks.
    /// Read as distinct values and compared in memory, because SQLite and SQL Server compare strings with different case rules.
    /// </summary>
    private async Task<HashSet<string>> CodesInUseAsync(string category, CancellationToken cancellationToken)
    {
        List<string> used = category switch
        {
            LookupCategories.SystemType => await db.Records
                .Where(r => r.TypeCode != null)
                .Select(r => r.TypeCode!)
                .Distinct()
                .ToListAsync(cancellationToken),
            LookupCategories.SystemClass => await db.Records.OfType<SystemRecord>()
                .Where(s => s.ClassCode != null)
                .Select(s => s.ClassCode!)
                .Distinct()
                .ToListAsync(cancellationToken),
            LookupCategories.Environment => await db.FieldIndex
                .Where(f => f.TermKind == IndexTermKind.Environment)
                .Select(f => f.Value)
                .Distinct()
                .ToListAsync(cancellationToken),
            LookupCategories.LinkType =>
            [
                .. await db.RecordLinks
                    .Select(l => l.LinkTypeCode)
                    .Distinct()
                    .ToListAsync(cancellationToken),
                .. await db.FieldIndex
                    .Where(f => f.TermKind == IndexTermKind.LinkType)
                    .Select(f => f.Value)
                    .Distinct()
                    .ToListAsync(cancellationToken),
            ],
            _ => [],
        };
        return new HashSet<string>(used, StringComparer.OrdinalIgnoreCase);
    }

    private static string UnknownCategory(string category) => $"There is no lookup category named '{category}'.";

    private static string InUseMessage(IReadOnlyList<string> codes) => codes.Count == 1
        ? $"{codes[0]} is in use, so it can't be deleted. Deactivate it instead."
        : $"{string.Join(", ", codes)} are in use, so they can't be deleted. Deactivate them instead.";
}
