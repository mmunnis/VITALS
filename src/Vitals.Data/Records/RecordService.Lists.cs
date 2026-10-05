using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;

namespace Vitals.Data.Records;

/// <summary>
/// <c>GET systems</c> (spec 5). Filters match ignoring case; <paramref name="Owner"/> matches part of the owner's name
/// or email, and <paramref name="Q"/> part of the name or of any alias (sub-project 2 spec 5). <paramref name="Archived"/>
/// false lists active systems (the default), true lists archived ones.
/// </summary>
public sealed record SystemListQuery(
    int Page = 1,
    int PageSize = 25,
    string? TypeCode = null,
    string? ClassCode = null,
    string? Owner = null,
    Guid? TemplateId = null,
    bool Archived = false,
    string? Q = null);

public sealed record SystemSummary(
    Guid Id,
    string Name,
    string? ShortDescription,
    IReadOnlyList<string> Aliases,
    string? TypeCode,
    string? ClassCode,
    string? OwnerName,
    string? OwnerEmail,
    Guid TemplateId,
    string TemplateName,
    DateOnly NextReviewDue,
    DateTime? LastReviewedAt,
    bool IsArchived,
    DateTime UpdatedAt,
    int ExpiringSoon,
    DateOnly? SoonestExpiry);

/// <summary>One page of a list, with the total across all pages.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public sealed partial class RecordService
{
    public const int MaxPageSize = 200;

    /// <summary>The longest name filter accepted, after trimming.</summary>
    public const int MaxQueryLength = 100;

    /// <summary>A certificate or secret counts as expiring soon when it expires within this many days, or already has.</summary>
    public const int ExpiringSoonDays = 30;

    /// <summary>
    /// Systems ordered by name. At a few hundred systems the summary columns (never the document) are read and then
    /// filtered, sorted and paged in memory, so text compares the same way on SQLite and SQL Server and nothing is
    /// queried inside JSON (the aliases are a JSON column, read whole).
    /// </summary>
    public async Task<OperationResult<PagedResult<SystemSummary>>> ListSystemsAsync(SystemListQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var errors = new List<FieldError>();
        if (query.Page < 1)
        {
            errors.Add(new FieldError("page", "Use a page number of 1 or more."));
        }

        if (query.PageSize is < 1 or > MaxPageSize)
        {
            errors.Add(new FieldError("pageSize", $"Use a page size from 1 to {MaxPageSize}."));
        }

        var q = query.Q?.Trim();
        if (q?.Length > MaxQueryLength)
        {
            errors.Add(new FieldError("q", $"Use at most {MaxQueryLength} characters."));
        }

        if (errors.Count > 0)
        {
            return OperationResult<PagedResult<SystemSummary>>.Invalid(errors);
        }

        var systems = db.Records.OfType<SystemRecord>().AsNoTracking().Where(s => s.IsArchived == query.Archived);
        if (query.TemplateId is { } templateId)
        {
            systems = systems.Where(s => s.TemplateId == templateId);
        }

        var rows = await systems
            .Select(s => new
            {
                s.Id,
                s.Name,
                s.ShortDescription,
                s.Aliases,
                s.TypeCode,
                s.ClassCode,
                s.OwnerName,
                s.OwnerEmail,
                s.TemplateId,
                s.NextReviewDue,
                s.LastReviewedAt,
                s.IsArchived,
                s.ArchiveBatchId,
                s.CreatedAt,
                s.UpdatedAt,
            })
            .ToListAsync(cancellationToken);
        var templateNames = await db.Templates.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);

        var type = query.TypeCode?.Trim();
        var systemClass = query.ClassCode?.Trim();
        var owner = query.Owner?.Trim();
        var matching = rows
            .Where(s => string.IsNullOrEmpty(q)
                || s.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                || s.Aliases.Any(alias => alias.Contains(q, StringComparison.OrdinalIgnoreCase)))
            .Where(s => string.IsNullOrEmpty(type) || string.Equals(s.TypeCode, type, StringComparison.OrdinalIgnoreCase))
            .Where(s => string.IsNullOrEmpty(systemClass) || string.Equals(s.ClassCode, systemClass, StringComparison.OrdinalIgnoreCase))
            .Where(s => string.IsNullOrEmpty(owner)
                || (s.OwnerName?.Contains(owner, StringComparison.OrdinalIgnoreCase) ?? false)
                || (s.OwnerEmail?.Contains(owner, StringComparison.OrdinalIgnoreCase) ?? false))
            .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(s => s.CreatedAt)
            .ToList();

        var pageRows = matching
            .Skip((int)Math.Min((long)(query.Page - 1) * query.PageSize, int.MaxValue))
            .Take(query.PageSize)
            .ToList();
        var expiring = await ExpiringSoonAsync(pageRows.Select(s => (s.Id, s.IsArchived, s.ArchiveBatchId)).ToList(), cancellationToken);
        var page = pageRows
            .Select(s => new SystemSummary(
                s.Id,
                s.Name,
                s.ShortDescription,
                s.Aliases,
                s.TypeCode,
                s.ClassCode,
                s.OwnerName,
                s.OwnerEmail,
                s.TemplateId,
                templateNames.GetValueOrDefault(s.TemplateId, string.Empty),
                s.NextReviewDue,
                s.LastReviewedAt,
                s.IsArchived,
                s.UpdatedAt,
                expiring.TryGetValue(s.Id, out var soon) ? soon.Count : 0,
                expiring.TryGetValue(s.Id, out soon) ? soon.Soonest : null))
            .ToList();
        return OperationResult<PagedResult<SystemSummary>>.Ok(new PagedResult<SystemSummary>(page, matching.Count, query.Page, query.PageSize));
    }

    /// <summary>
    /// For each system, how many certificates and secrets have expired or expire within <see cref="ExpiringSoonDays"/>
    /// days (today is the UTC day, as for review dates), counting those of its components, and the soonest of their
    /// dates. Read from <c>ExpiryWatches</c>. An active system counts its active components only; an archived system
    /// counts its own items and those of the components archived with it (the same archive batch).
    /// </summary>
    private async Task<Dictionary<Guid, (int Count, DateOnly Soonest)>> ExpiringSoonAsync(
        IReadOnlyList<(Guid Id, bool IsArchived, Guid? ArchiveBatchId)> systems,
        CancellationToken cancellationToken)
    {
        if (systems.Count == 0)
        {
            return [];
        }

        var limit = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).AddDays(ExpiringSoonDays);
        var ids = systems.Select(s => s.Id).ToList();
        var watches = await db.ExpiryWatches
            .AsNoTracking()
            .Where(w => ids.Contains(w.SystemId) && (w.Kind == WatchKind.Certificate || w.Kind == WatchKind.Secret) && w.ExpiresOn <= limit)
            .Join(db.Records, w => w.RecordId, r => r.Id, (w, r) => new { w.SystemId, w.RecordId, w.ExpiresOn, r.IsArchived, r.ArchiveBatchId })
            .ToListAsync(cancellationToken);
        var bySystem = systems.ToDictionary(s => s.Id);
        return watches
            .Where(w =>
            {
                var system = bySystem[w.SystemId];
                return w.RecordId == system.Id
                    || (system.IsArchived
                        ? w.IsArchived && w.ArchiveBatchId is not null && w.ArchiveBatchId == system.ArchiveBatchId
                        : !w.IsArchived);
            })
            .GroupBy(w => w.SystemId)
            .ToDictionary(g => g.Key, g => (g.Count(), g.Min(w => w.ExpiresOn)));
    }

    /// <summary><c>GET systems/{id}/components</c>: the system's component tree, ordered by SortOrder then name.</summary>
    public async Task<OperationResult<IReadOnlyList<ComponentNode>>> ListComponentsAsync(
        Guid systemId,
        bool includeArchived = false,
        CancellationToken cancellationToken = default)
    {
        if (!await db.Records.OfType<SystemRecord>().AnyAsync(s => s.Id == systemId, cancellationToken))
        {
            return OperationResult<IReadOnlyList<ComponentNode>>.NotFound(SystemMissingMessage);
        }

        var rows = await ComponentRowsAsync(db.Records.OfType<ComponentRecord>().Where(c => c.SystemId == systemId), includeArchived, cancellationToken);
        return OperationResult<IReadOnlyList<ComponentNode>>.Ok(Tree(rows, null));
    }

    private sealed record ComponentRow(
        Guid Id,
        Guid? ParentComponentId,
        string Name,
        string? ShortDescription,
        string? TypeCode,
        Guid TemplateId,
        int SortOrder,
        DateOnly NextReviewDue,
        bool IsArchived,
        DateTime CreatedAt);

    private static async Task<List<ComponentRow>> ComponentRowsAsync(IQueryable<ComponentRecord> components, bool includeArchived, CancellationToken cancellationToken)
    {
        if (!includeArchived)
        {
            components = components.Where(c => !c.IsArchived);
        }

        return await components
            .AsNoTracking()
            .Select(c => new ComponentRow(c.Id, c.ParentComponentId, c.Name, c.ShortDescription, c.TypeCode, c.TemplateId, c.SortOrder, c.NextReviewDue, c.IsArchived, c.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// The tree under <paramref name="rootId"/> (null: the system itself). A row is at the top level when its parent is
    /// the root, or when its parent is not among <paramref name="rows"/> (a component left under a parent that was
    /// archived or moved by a save that raced with its own, say), so such data stays visible. A row that names itself as
    /// its parent is skipped, so bad data cannot recurse forever.
    /// </summary>
    private static List<ComponentNode> Tree(IReadOnlyList<ComponentRow> rows, Guid? rootId)
    {
        var ids = rows.Select(r => r.Id).ToHashSet();
        return Nodes(rows, r => r.Id != r.ParentComponentId
            && (r.ParentComponentId == rootId || (r.ParentComponentId is { } parent && !ids.Contains(parent))));
    }

    private static List<ComponentNode> Nodes(IReadOnlyList<ComponentRow> rows, Func<ComponentRow, bool> select) =>
        rows
            .Where(select)
            .OrderBy(r => r.SortOrder)
            .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.CreatedAt)
            .Select(r => new ComponentNode(
                r.Id,
                r.ParentComponentId,
                r.Name,
                r.ShortDescription,
                r.TypeCode,
                r.TemplateId,
                r.SortOrder,
                r.NextReviewDue,
                r.IsArchived,
                Nodes(rows, child => child.ParentComponentId == r.Id && child.Id != r.Id)))
            .ToList();
}
