using Microsoft.EntityFrameworkCore;
using Vitals.Api.Contracts;
using Vitals.Core.Search;
using Vitals.Data;
using Vitals.Data.Lookups;
using Vitals.Search.Index;
using Vitals.Search.Query;

namespace Vitals.Api.Search;

/// <summary>
/// What people read for the values search filters by: the lookups' codes and labels (types, classes, environments),
/// templates' names, and the kinds of hit. The index holds codes in lower case, so they are matched ignoring case.
/// </summary>
public sealed class SearchLabels
{
    private static readonly IReadOnlyDictionary<SearchHitKind, string> KindLabels = new Dictionary<SearchHitKind, string>
    {
        [SearchHitKind.System] = "System",
        [SearchHitKind.Component] = "Component",
        [SearchHitKind.Field] = "Field",
        [SearchHitKind.KnowledgeEntry] = "Knowledge entry",
        [SearchHitKind.Attachment] = "Attachment",
    };

    private readonly Dictionary<string, List<(string Code, string Label)>> _lookups;
    private readonly List<(Guid Id, string Name, bool IsArchived)> _templates;

    private SearchLabels(Dictionary<string, List<(string Code, string Label)>> lookups, List<(Guid Id, string Name, bool IsArchived)> templates)
    {
        _lookups = lookups;
        _templates = templates;
    }

    public static async Task<SearchLabels> LoadAsync(VitalsDbContext db, CancellationToken cancellationToken)
    {
        var lookups = await db.LookupValues
            .AsNoTracking()
            .Where(l => l.Category == LookupCategories.SystemType || l.Category == LookupCategories.SystemClass || l.Category == LookupCategories.Environment)
            .OrderBy(l => l.SortOrder)
            .Select(l => new { l.Category, l.Code, l.Label })
            .ToListAsync(cancellationToken);
        // A template not yet published (admin 6b's drafts) has no records, and only Administrators know of it.
        var templates = await db.Templates.AsNoTracking().Where(t => t.CurrentVersion > 0).Select(t => new { t.Id, t.Name, t.IsArchived }).ToListAsync(cancellationToken);
        return new SearchLabels(
            lookups.GroupBy(l => l.Category).ToDictionary(g => g.Key, g => g.Select(l => (l.Code, l.Label)).ToList()),
            [.. templates.OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase).Select(t => (t.Id, t.Name, t.IsArchived))]);
    }

    /// <summary>A class code in the lookup's spelling ("a" is "A").</summary>
    public string? ClassCode(string? code) =>
        code is null ? null : Find(LookupCategories.SystemClass, code)?.Code ?? code;

    /// <summary>A system type's label ("vended" is "Vended"), or the code when the lookups don't have it.</summary>
    public string? TypeLabel(string? code) =>
        code is null ? null : Find(LookupCategories.SystemType, code)?.Label ?? code;

    /// <summary>An environment as the lookup labels it, or as written when the lookups don't have it.</summary>
    public string? EnvironmentLabel(string? code) =>
        code is null ? null : Find(LookupCategories.Environment, code)?.Label ?? code;

    /// <summary>A template's name, or null for one VITALS doesn't have.</summary>
    public string? TemplateName(Guid id) =>
        _templates.FirstOrDefault(t => t.Id == id).Name;

    public SearchCountsResponse Counts(SearchCounts counts) => new(
        [.. counts.Kinds.Select(c => new SearchCountResponse(c.Value, KindLabels[Enum.GetValues<SearchHitKind>().First(k => IndexFields.KindName(k) == c.Value)], c.Count))],
        Coded(LookupCategories.SystemType, counts.Types),
        Coded(LookupCategories.SystemClass, counts.Classes),
        [.. Templates(counts.Templates)],
        [.. counts.Owners.Select(c => new SearchCountResponse(c.Value, c.Value, c.Count))],
        Coded(LookupCategories.Environment, counts.Environments),
        [new("active", "Active", counts.Active), new("archived", "Archived", counts.Archived)]);

    /// <summary>Every code of the category in its order, with its count (0 when none), then any code the hits hold that the lookups don't.</summary>
    private List<SearchCountResponse> Coded(string category, IReadOnlyList<SearchCount> counts)
    {
        var byValue = counts.ToDictionary(c => c.Value, c => c.Count, StringComparer.OrdinalIgnoreCase);
        var known = _lookups.GetValueOrDefault(category) ?? [];
        return
        [
            .. known.Select(l => new SearchCountResponse(l.Code, l.Label, byValue.GetValueOrDefault(l.Code))),
            .. counts.Where(c => !known.Any(l => l.Code.Equals(c.Value, StringComparison.OrdinalIgnoreCase))).Select(c => new SearchCountResponse(c.Value, c.Value, c.Count)),
        ];
    }

    /// <summary>Every template in use (archived ones only when hits have them), by name.</summary>
    private IEnumerable<SearchCountResponse> Templates(IReadOnlyList<SearchCount> counts)
    {
        var byValue = counts.ToDictionary(c => c.Value, c => c.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var (id, name, isArchived) in _templates)
        {
            var count = byValue.GetValueOrDefault(id.ToString());
            if (!isArchived || count > 0)
            {
                yield return new SearchCountResponse(id.ToString(), name, count);
            }
        }
    }

    private (string Code, string Label)? Find(string category, string code) =>
        _lookups.GetValueOrDefault(category)?.FirstOrDefault(l => l.Code.Equals(code, StringComparison.OrdinalIgnoreCase)) is { Code: not null } found ? found : null;
}
