using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Data.Entities;

namespace Vitals.Data.Records;

/// <summary><c>GET records/lookup</c> (sub-project 2 spec 5, item 4): the text typed into the record picker, and how many of each kind of match to return.</summary>
public sealed record RecordLookupQuery(string? Q, int Limit = RecordService.DefaultLookupLimit);

/// <summary>What a lookup result matched: the record's name, one of its aliases, or a host name it lists.</summary>
public enum LookupMatch
{
    Name,
    Alias,
    Host,
}

/// <summary>A host name that matched: the name (lower case), and where it sits in its record.</summary>
public sealed record RecordLookupHost(string Name, HostSource Source);

/// <summary>
/// One result of the record picker: an active system or component, with what the picker shows of it, and what
/// matched. <see cref="ClassCode"/> is a system's class, or a component's system's. A host match carries the host name
/// and where it sits (<see cref="Host"/>).
/// </summary>
public sealed record RecordLookupItem(
    Guid RecordId,
    RecordKind Kind,
    string Name,
    Guid? SystemId,
    string? SystemName,
    string? ShortDescription,
    string? ClassCode,
    string? TypeCode,
    Guid TemplateId,
    string TemplateName,
    LookupMatch Match,
    string? Alias,
    RecordLookupHost? Host);

public sealed partial class RecordService
{
    public const int DefaultLookupLimit = 20;

    public const int MaxLookupLimit = 50;

    /// <summary>Shorter text finds nothing: one letter would list most of the catalogue and its host names.</summary>
    public const int MinLookupLength = 2;

    /// <summary>
    /// The record picker's lookup. Active systems and components whose name or an alias contains the text (ignoring
    /// case; names that start with it first), and host names (servers' hosts and DNS aliases, host-name fields) that
    /// start with it, from <c>FieldIndex</c>. Each kind of match is limited to <see cref="RecordLookupQuery.Limit"/>.
    /// Names and aliases are read and compared in memory, as <see cref="ListSystemsAsync"/> does; host names are
    /// compared in the database by their lower-case start (a LIKE prefix, whose wildcards EF escapes).
    /// </summary>
    public async Task<OperationResult<IReadOnlyList<RecordLookupItem>>> LookupAsync(RecordLookupQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var errors = new List<FieldError>();
        var q = query.Q?.Trim() ?? string.Empty;
        if (q.Length > MaxQueryLength)
        {
            errors.Add(new FieldError("q", $"Use at most {MaxQueryLength} characters."));
        }

        if (query.Limit is < 1 or > MaxLookupLimit)
        {
            errors.Add(new FieldError("limit", $"Use a limit from 1 to {MaxLookupLimit}."));
        }

        if (errors.Count > 0)
        {
            return OperationResult<IReadOnlyList<RecordLookupItem>>.Invalid(errors);
        }

        if (q.Length < MinLookupLength)
        {
            return OperationResult<IReadOnlyList<RecordLookupItem>>.Ok([]);
        }

        var systems = await db.Records.OfType<SystemRecord>()
            .AsNoTracking()
            .Where(s => !s.IsArchived)
            .Select(s => new LookupRow(s.Id, RecordKind.System, s.Name, s.ShortDescription, s.Aliases, s.TypeCode, s.TemplateId, null, s.ClassCode))
            .ToListAsync(cancellationToken);
        var components = await db.Records.OfType<ComponentRecord>()
            .AsNoTracking()
            .Where(c => !c.IsArchived)
            .Select(c => new LookupRow(c.Id, RecordKind.Component, c.Name, c.ShortDescription, c.Aliases, c.TypeCode, c.TemplateId, c.SystemId, null))
            .ToListAsync(cancellationToken);
        var templateNames = await db.Templates.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);
        var bySystem = systems.ToDictionary(s => s.Id);
        var rows = systems.Concat(components).ToDictionary(r => r.Id);

        RecordLookupItem Item(LookupRow row, LookupMatch match, string? alias = null, RecordLookupHost? host = null)
        {
            var system = row.SystemId is { } systemId ? bySystem.GetValueOrDefault(systemId) : null;
            return new RecordLookupItem(
                row.Id,
                row.Kind,
                row.Name,
                row.SystemId,
                system?.Name,
                row.ShortDescription,
                row.ClassCode ?? system?.ClassCode,
                row.TypeCode,
                row.TemplateId,
                templateNames.GetValueOrDefault(row.TemplateId, string.Empty),
                match,
                alias,
                host);
        }

        IEnumerable<RecordLookupItem> ByName(IEnumerable<LookupRow> candidates) =>
            candidates
                .Select(row => (Row: row, Named: row.Name.Contains(q, StringComparison.OrdinalIgnoreCase), Alias: row.Aliases.FirstOrDefault(a => a.Contains(q, StringComparison.OrdinalIgnoreCase))))
                .Where(m => m.Named || m.Alias is not null)
                .OrderBy(m => m.Named && m.Row.Name.StartsWith(q, StringComparison.OrdinalIgnoreCase) ? 0 : m.Named ? 1 : 2)
                .ThenBy(m => m.Row.Name, StringComparer.OrdinalIgnoreCase)
                .Take(query.Limit)
                .Select(m => m.Named ? Item(m.Row, LookupMatch.Name) : Item(m.Row, LookupMatch.Alias, alias: m.Alias));

        // Active records' host names, in a fixed order, so the cap keeps the same first names every time.
        var prefix = q.ToLowerInvariant();
        var terms = await db.FieldIndex
            .AsNoTracking()
            .Where(t => t.TermKind == IndexTermKind.Host && t.Value.StartsWith(prefix) && db.Records.Any(r => r.Id == t.RecordId && !r.IsArchived))
            .OrderBy(t => t.Value)
            .ThenBy(t => t.RecordId)
            .Select(t => new { t.RecordId, t.FieldKey, t.Value })
            .Take(MaxHostTerms)
            .ToListAsync(cancellationToken);
        var matched = terms
            .Where(t => rows.ContainsKey(t.RecordId))
            .GroupBy(t => (t.RecordId, t.Value))
            .OrderBy(g => g.Key.Value, StringComparer.Ordinal)
            .ThenBy(g => rows[g.Key.RecordId].Name, StringComparer.OrdinalIgnoreCase)
            .Take(query.Limit)
            .ToList();
        var places = await PlacesAsync(matched.Select(g => g.Key.RecordId).Distinct().ToList(), cancellationToken);

        // A host name a record lists in several fields (a server's host and a certificate's "installed on", say) is
        // described by where it means most: a server, then a server's DNS alias, then any other field.
        var hosts = matched.Select(g =>
        {
            var place = places[g.Key.RecordId];
            var source = g
                .Select(t => HostSources.Find(place.Layout, place.Document, t.FieldKey, t.Value))
                .OrderBy(s => s.Kind)
                .ThenBy(s => s.FieldKey, StringComparer.Ordinal)
                .First();
            return Item(rows[g.Key.RecordId], LookupMatch.Host, host: new RecordLookupHost(g.Key.Value, source));
        });

        return OperationResult<IReadOnlyList<RecordLookupItem>>.Ok([.. ByName(systems), .. ByName(components), .. hosts]);
    }

    /// <summary>The most host-name rows one lookup reads (before it keeps one per record and host, and the limit).</summary>
    private const int MaxHostTerms = 1000;

    /// <summary>
    /// The documents and layouts of the records whose host names matched, to say where each host sits. Each template
    /// version they follow is read once.
    /// </summary>
    private async Task<Dictionary<Guid, (RecordDocument Document, EffectiveLayout Layout)>> PlacesAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken)
    {
        var records = await db.Records.AsNoTracking().Where(r => ids.Contains(r.Id)).Select(r => new { r.Id, r.Document, r.TemplateId, r.TemplateVersion }).ToListAsync(cancellationToken);
        var definitions = new Dictionary<(Guid, int), Vitals.Core.Templates.TemplateDefinition>();
        var places = new Dictionary<Guid, (RecordDocument, EffectiveLayout)>();
        foreach (var record in records)
        {
            if (!definitions.TryGetValue((record.TemplateId, record.TemplateVersion), out var definition))
            {
                definition = await DefinitionAsync(record.TemplateId, record.TemplateVersion, cancellationToken);
                definitions[(record.TemplateId, record.TemplateVersion)] = definition;
            }

            var document = RecordDocument.FromJson(record.Document);
            places[record.Id] = (document, EffectiveLayout.Build(definition, document));
        }

        return places;
    }

    private sealed record LookupRow(
        Guid Id,
        RecordKind Kind,
        string Name,
        string? ShortDescription,
        IReadOnlyList<string> Aliases,
        string? TypeCode,
        Guid TemplateId,
        Guid? SystemId,
        string? ClassCode);
}
