using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Lookups;
using Vitals.Data.Records;

namespace Vitals.Data.Links;

/// <summary>A new link from the record in the URL to <paramref name="ToRecordId"/>.</summary>
public sealed record LinkInput(Guid ToRecordId, string? LinkTypeCode, string? Note = null);

public enum LinkDirection
{
    /// <summary>This record is the link's From side; the label is the link type's label ("Depends on").</summary>
    Outgoing,

    /// <summary>This record is the link's To side; the label is the inverse label ("Required by").</summary>
    Incoming,
}

/// <summary>
/// A link as one of its two records sees it: <see cref="RecordId"/> is that record (a system listed with its components
/// shows its components' links too). The other record comes with what a link needs to show it: its system (for a
/// component), its class (a component's system's) and its template.
/// </summary>
public sealed record RecordLinkView(
    Guid Id,
    Guid RecordId,
    LinkDirection Direction,
    Guid OtherRecordId,
    string OtherRecordName,
    RecordKind OtherRecordKind,
    bool OtherRecordIsArchived,
    Guid? OtherRecordSystemId,
    string? OtherRecordSystemName,
    string? OtherRecordClassCode,
    Guid OtherRecordTemplateId,
    string LinkTypeCode,
    string Label,
    string? Note);

/// <summary>
/// Relationships between records (spec 4.5), shown on both records. A link joins two different existing records, at
/// most once per link type and direction. New links need an active LinkType code, stored in the lookup's spelling.
/// Links are their own rows, so they never touch a record's stamp. An active record may link to or unlink from an
/// archived one (Harbor HR "replaced by" a retired system); only links between two archived records cannot change.
/// The caller chooses the direction: the record in the URL is the link's From side.
/// </summary>
public sealed class LinkService(VitalsDbContext db)
{
    private const string RecordMissingMessage = "This system or component does not exist.";
    private const string BothArchivedMessage = "Both records are archived. Restore one of them before changing their links.";

    /// <summary>
    /// Every link of a record, in both directions: outgoing first, then by label and by the other record's name. With
    /// <paramref name="includeComponents"/>, the links of the components its page shows follow (sub-project 2 spec 3a: a
    /// database server's page gathers its databases' links), each component's in its name's order; a link between two of
    /// them is listed on each side.
    /// </summary>
    public async Task<OperationResult<IReadOnlyList<RecordLinkView>>> ListForRecordAsync(Guid recordId, bool includeComponents = false, CancellationToken cancellationToken = default)
    {
        var record = await db.Records.AsNoTracking().Where(r => r.Id == recordId).Select(r => new { r.Id, IsSystem = r is SystemRecord, r.IsArchived, r.ArchiveBatchId }).SingleOrDefaultAsync(cancellationToken);
        if (record is null)
        {
            return OperationResult<IReadOnlyList<RecordLinkView>>.NotFound(RecordMissingMessage);
        }

        var below = includeComponents
            ? await ComponentsBelow.Of(db, record.Id, record.IsSystem, record.IsArchived, record.ArchiveBatchId).AsNoTracking().Select(c => new { c.Id, c.Name }).ToListAsync(cancellationToken)
            : [];
        var order = below.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).Select(c => c.Id).Prepend(record.Id).ToList();
        var links = await db.RecordLinks
            .AsNoTracking()
            .Where(l => order.Contains(l.FromRecordId) || order.Contains(l.ToRecordId))
            .ToListAsync(cancellationToken);
        var otherIds = links.SelectMany(l => new[] { l.FromRecordId, l.ToRecordId }).Distinct().ToList();
        var others = await InfoAsync(otherIds, cancellationToken);
        var types = await LinkTypesAsync(cancellationToken);

        return OperationResult<IReadOnlyList<RecordLinkView>>.Ok(links
            .SelectMany(l => new[]
            {
                order.Contains(l.FromRecordId) ? View(l, l.FromRecordId, LinkDirection.Outgoing, others[l.ToRecordId], types) : null,
                order.Contains(l.ToRecordId) ? View(l, l.ToRecordId, LinkDirection.Incoming, others[l.FromRecordId], types) : null,
            })
            .OfType<RecordLinkView>()
            .OrderBy(v => order.IndexOf(v.RecordId))
            .ThenBy(v => v.Direction)
            .ThenBy(v => v.Label, StringComparer.OrdinalIgnoreCase)
            .ThenBy(v => v.OtherRecordName, StringComparer.OrdinalIgnoreCase)
            .ToList());
    }

    public async Task<OperationResult<RecordLinkView>> CreateAsync(Guid fromRecordId, LinkInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var from = await RecordAsync(fromRecordId, cancellationToken);
        if (from is null)
        {
            return OperationResult<RecordLinkView>.NotFound(RecordMissingMessage);
        }

        var errors = new List<FieldError>();
        RecordInfo? to = null;
        if (input.ToRecordId == fromRecordId)
        {
            errors.Add(new FieldError("toRecordId", "A record can't link to itself."));
        }
        else if ((to = await RecordAsync(input.ToRecordId, cancellationToken)) is null)
        {
            errors.Add(new FieldError("toRecordId", "Choose a system or component."));
        }

        var types = await LinkTypesAsync(cancellationToken);
        var code = input.LinkTypeCode?.Trim();
        LookupValueEntity? type = null;
        if (string.IsNullOrEmpty(code))
        {
            errors.Add(new FieldError("linkTypeCode", "Choose a link type."));
        }
        else if (!types.TryGetValue(code, out type))
        {
            errors.Add(new FieldError("linkTypeCode", $"{code} is not a link type."));
        }
        else if (!type.IsActive)
        {
            errors.Add(new FieldError("linkTypeCode", $"{type.Label} is no longer offered. Choose another link type."));
        }

        var note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim();
        if (note?.Length > ColumnLengths.Note)
        {
            errors.Add(new FieldError("note", $"Use at most {ColumnLengths.Note} characters."));
        }

        if (errors.Count > 0)
        {
            return OperationResult<RecordLinkView>.Invalid(errors);
        }

        if (from.IsArchived && to!.IsArchived)
        {
            return OperationResult<RecordLinkView>.Conflict(BothArchivedMessage);
        }

        if (await ExistsAsync(from.Id, to!.Id, type!.Code, cancellationToken))
        {
            return OperationResult<RecordLinkView>.Conflict(DuplicateMessage(from, to, type));
        }

        var link = new RecordLinkEntity { FromRecordId = from.Id, ToRecordId = to.Id, LinkTypeCode = type.Code, Note = note };
        db.RecordLinks.Add(link);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // The unique index on (From, To, LinkType) is the safety net for two saves of the same link at once.
            db.ChangeTracker.Clear();
            if (await ExistsAsync(from.Id, to.Id, type.Code, cancellationToken))
            {
                return OperationResult<RecordLinkView>.Conflict(DuplicateMessage(from, to, type));
            }

            throw;
        }

        return OperationResult<RecordLinkView>.Ok(View(link, from.Id, LinkDirection.Outgoing, (await InfoAsync([to.Id], cancellationToken))[to.Id], types));
    }

    public async Task<OperationResult<Guid>> DeleteAsync(Guid linkId, CancellationToken cancellationToken = default)
    {
        var link = await db.RecordLinks.SingleOrDefaultAsync(l => l.Id == linkId, cancellationToken);
        if (link is null)
        {
            return OperationResult<Guid>.NotFound("This link does not exist.");
        }

        if (await db.Records.CountAsync(r => (r.Id == link.FromRecordId || r.Id == link.ToRecordId) && r.IsArchived, cancellationToken) == 2)
        {
            return OperationResult<Guid>.Conflict(BothArchivedMessage);
        }

        db.RecordLinks.Remove(link);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone else deleted it first: the link is gone either way.
            db.ChangeTracker.Clear();
        }

        return OperationResult<Guid>.Ok(linkId);
    }

    /// <summary>Compared in memory, ignoring case: SQLite and SQL Server compare strings with different case rules.</summary>
    private async Task<bool> ExistsAsync(Guid fromId, Guid toId, string code, CancellationToken cancellationToken)
    {
        var codes = await db.RecordLinks
            .AsNoTracking()
            .Where(l => l.FromRecordId == fromId && l.ToRecordId == toId)
            .Select(l => l.LinkTypeCode)
            .ToListAsync(cancellationToken);
        return codes.Contains(code, StringComparer.OrdinalIgnoreCase);
    }

    private static string DuplicateMessage(RecordInfo from, RecordInfo to, LookupValueEntity type) =>
        $"{from.Name} is already linked to {to.Name} as \"{type.Label}\".";

    private async Task<Dictionary<string, LookupValueEntity>> LinkTypesAsync(CancellationToken cancellationToken) =>
        ByCode(await db.LookupValues.AsNoTracking().Where(l => l.Category == LookupCategories.LinkType).OrderBy(l => l.SortOrder).ThenBy(l => l.Id).ToListAsync(cancellationToken));

    /// <summary>
    /// The link types by code, ignoring case. Hand-edited data may hold two codes that differ only by case (SQLite
    /// would refuse them, other databases may not): the first one wins instead of throwing.
    /// </summary>
    internal static Dictionary<string, LookupValueEntity> ByCode(IEnumerable<LookupValueEntity> types) =>
        types.GroupBy(l => l.Code, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

    /// <summary>Outgoing links read with the label, incoming ones with the inverse label (the code if the type is gone).</summary>
    private static RecordLinkView View(RecordLinkEntity link, Guid recordId, LinkDirection direction, OtherInfo other, Dictionary<string, LookupValueEntity> types)
    {
        var type = types.GetValueOrDefault(link.LinkTypeCode);
        var label = direction == LinkDirection.Outgoing ? type?.Label : type?.InverseLabel ?? type?.Label;
        return new RecordLinkView(
            link.Id,
            recordId,
            direction,
            other.Id,
            other.Name,
            other.Kind,
            other.IsArchived,
            other.SystemId,
            other.SystemName,
            other.ClassCode,
            other.TemplateId,
            link.LinkTypeCode,
            label ?? link.LinkTypeCode,
            link.Note);
    }

    private sealed record RecordInfo(Guid Id, string Name, RecordKind Kind, bool IsArchived);

    /// <summary>The other record of a link, with its system (for a component), its class (a component's system's) and its template.</summary>
    private sealed record OtherInfo(Guid Id, string Name, RecordKind Kind, bool IsArchived, Guid? SystemId, string? SystemName, string? ClassCode, Guid TemplateId);

    private async Task<Dictionary<Guid, OtherInfo>> InfoAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken)
    {
        var systems = await db.Records.OfType<SystemRecord>().AsNoTracking().Where(s => ids.Contains(s.Id))
            .Select(s => new OtherInfo(s.Id, s.Name, RecordKind.System, s.IsArchived, null, null, s.ClassCode, s.TemplateId))
            .ToListAsync(cancellationToken);
        var components = await db.Records.OfType<ComponentRecord>().AsNoTracking().Where(c => ids.Contains(c.Id))
            .Select(c => new { c.Id, c.Name, c.IsArchived, c.SystemId, c.TemplateId })
            .ToListAsync(cancellationToken);
        var systemIds = components.Select(c => c.SystemId).Distinct().ToList();
        var parents = await db.Records.OfType<SystemRecord>().AsNoTracking().Where(s => systemIds.Contains(s.Id))
            .Select(s => new { s.Id, s.Name, s.ClassCode })
            .ToDictionaryAsync(s => s.Id, cancellationToken);
        return systems
            .Concat(components.Select(c => new OtherInfo(c.Id, c.Name, RecordKind.Component, c.IsArchived, c.SystemId, parents.GetValueOrDefault(c.SystemId)?.Name, parents.GetValueOrDefault(c.SystemId)?.ClassCode, c.TemplateId)))
            .ToDictionary(o => o.Id);
    }

    /// <summary>Filter before projecting: EF cannot translate a filter on the constructed record.</summary>
    private static IQueryable<RecordInfo> Project(IQueryable<RecordEntity> records) =>
        records
            .AsNoTracking()
            .Select(r => new RecordInfo(r.Id, r.Name, r is SystemRecord ? RecordKind.System : RecordKind.Component, r.IsArchived));

    private Task<RecordInfo?> RecordAsync(Guid id, CancellationToken cancellationToken) =>
        Project(db.Records.Where(r => r.Id == id)).SingleOrDefaultAsync(cancellationToken);
}
