using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;

namespace Vitals.Data.Lookups;

/// <summary>One code in a lookup category, as administrators read and write it.</summary>
public sealed record LookupValue(string Code, string Label, int SortOrder = 0, bool IsActive = true, int? ReviewCycleDays = null);

/// <summary>
/// Administrator-edited reference data (spec 4.5). Codes are compared ignoring case (OrdinalIgnoreCase) everywhere,
/// so "production" and "Production" are the same code, and a code keeps the spelling it was created with.
/// </summary>
public sealed class LookupService(VitalsDbContext db)
{
    public const int MinReviewCycleDays = 1;
    public const int MaxReviewCycleDays = 3650;

    public async Task<OperationResult<IReadOnlyList<LookupValue>>> ListAsync(
        string category,
        bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        if (!LookupCategories.TryNormalize(category, out var canonical))
        {
            return OperationResult<IReadOnlyList<LookupValue>>.NotFound(UnknownCategory(category));
        }

        return OperationResult<IReadOnlyList<LookupValue>>.Ok(await LoadAsync(canonical, includeInactive, cancellationToken));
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
    /// in use (Conflict: deactivate them instead). Changing a class's review cycle does not recompute NextReviewDue here;
    /// the review recompute service (Phase 2b) does that.
    /// </summary>
    public async Task<OperationResult<IReadOnlyList<LookupValue>>> ReplaceCategoryAsync(
        string category,
        IReadOnlyList<LookupValue?> values,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (!LookupCategories.TryNormalize(category, out var canonical))
        {
            return OperationResult<IReadOnlyList<LookupValue>>.NotFound(UnknownCategory(category));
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

            cleaned.Add(value with { Code = code, Label = label });
        }

        if (errors.Count > 0)
        {
            return OperationResult<IReadOnlyList<LookupValue>>.Invalid(errors);
        }

        var existing = await db.LookupValues.Where(l => l.Category == canonical).ToListAsync(cancellationToken);
        var removed = existing.Where(row => !codes.Contains(row.Code)).ToList();
        if (removed.Count > 0)
        {
            var inUse = await CodesInUseAsync(canonical, cancellationToken);
            var blocked = removed.Select(row => row.Code).Where(inUse.Contains).Order(StringComparer.OrdinalIgnoreCase).ToList();
            if (blocked.Count > 0)
            {
                return OperationResult<IReadOnlyList<LookupValue>>.Conflict(InUseMessage(blocked));
            }
        }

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
                });
                continue;
            }

            row.Label = value.Label;
            row.SortOrder = value.SortOrder;
            row.IsActive = value.IsActive;
            row.ReviewCycleDays = value.ReviewCycleDays;
        }

        db.LookupValues.RemoveRange(removed);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Someone else changed or deleted these rows since they were read (DbUpdateConcurrencyException is a
            // DbUpdateException), or added the same code.
            db.ChangeTracker.Clear();
            return OperationResult<IReadOnlyList<LookupValue>>.Conflict("Someone else changed these values. Reload them and try again.");
        }

        return OperationResult<IReadOnlyList<LookupValue>>.Ok(await LoadAsync(canonical, includeInactive: true, cancellationToken));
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
            .Select(l => new LookupValue(l.Code, l.Label, l.SortOrder, l.IsActive, l.ReviewCycleDays))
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
