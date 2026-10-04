using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Data.Lookups;

namespace Vitals.Data.Validation;

/// <summary>
/// The database implementation of <see cref="IFieldValidationContext"/>: a snapshot loaded once, before a record
/// document is validated, so field types never wait on I/O. It holds:
/// <list type="bullet">
/// <item>every Environment and LinkType code, active and inactive (inactive codes stay valid on existing values;
/// keeping them out of pickers for new values is the client's job);</item>
/// <item>the ids of the record's own attachments (none for a record that is not saved yet);</item>
/// <item>which of the record ids referenced by the document exist (archived records count as existing).
/// Ids the document does not reference are not loaded, so <see cref="RecordExists"/> is false for them.</item>
/// </list>
/// Codes are compared ignoring case (<see cref="StringComparer.OrdinalIgnoreCase"/>), the same rule
/// <see cref="LookupService"/> applies, so "production" matches the code "Production".
/// </summary>
public sealed class DbFieldValidationContext : IFieldValidationContext
{
    private const string RecordIdProperty = "recordId";

    private readonly HashSet<string> _environments;
    private readonly HashSet<string> _linkTypes;
    private readonly HashSet<Guid> _attachments;
    private readonly HashSet<Guid> _existingRecords;

    private DbFieldValidationContext(
        HashSet<string> environments,
        HashSet<string> linkTypes,
        HashSet<Guid> attachments,
        HashSet<Guid> existingRecords)
    {
        _environments = environments;
        _linkTypes = linkTypes;
        _attachments = attachments;
        _existingRecords = existingRecords;
    }

    /// <param name="recordId">The record being saved, or null for a new record.</param>
    /// <param name="document">The incoming document; every <c>recordId</c> property in its values is looked up.</param>
    public static async Task<DbFieldValidationContext> CreateAsync(
        VitalsDbContext db,
        Guid? recordId,
        RecordDocument document,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(document);

        var codes = await db.LookupValues
            .AsNoTracking()
            .Where(l => l.Category == LookupCategories.Environment || l.Category == LookupCategories.LinkType)
            .Select(l => new { l.Category, l.Code })
            .ToListAsync(cancellationToken);

        List<Guid> attachments = recordId is { } id
            ? await db.Attachments.AsNoTracking().Where(a => a.RecordId == id).Select(a => a.Id).ToListAsync(cancellationToken)
            : [];

        var referenced = ReferencedRecordIds(document.Values).ToList();
        List<Guid> existing = referenced.Count == 0
            ? []
            : await db.Records.AsNoTracking().Where(r => referenced.Contains(r.Id)).Select(r => r.Id).ToListAsync(cancellationToken);

        return new DbFieldValidationContext(
            codes.Where(c => c.Category == LookupCategories.Environment).Select(c => c.Code).ToHashSet(StringComparer.OrdinalIgnoreCase),
            codes.Where(c => c.Category == LookupCategories.LinkType).Select(c => c.Code).ToHashSet(StringComparer.OrdinalIgnoreCase),
            [.. attachments],
            [.. existing]);
    }

    public bool IsKnownEnvironment(string code) => _environments.Contains(code.Trim());

    public bool IsRecordAttachment(Guid attachmentId) => _attachments.Contains(attachmentId);

    public bool RecordExists(Guid recordId) => _existingRecords.Contains(recordId);

    public bool IsKnownLinkType(string code) => _linkTypes.Contains(code.Trim());

    /// <summary>The environment code as the lookup stores it ("Production" for "production"), or null when unknown.</summary>
    public string? CanonicalEnvironment(string code) => _environments.TryGetValue(code.Trim(), out var stored) ? stored : null;

    /// <summary>The link type code as the lookup stores it ("depends-on" for "Depends-On"), or null when unknown.</summary>
    public string? CanonicalLinkType(string code) => _linkTypes.TryGetValue(code.Trim(), out var stored) ? stored : null;

    /// <summary>Every property named <c>recordId</c> (any casing) whose value is a string that parses as a GUID, at any depth.</summary>
    internal static HashSet<Guid> ReferencedRecordIds(JsonNode? node)
    {
        var ids = new HashSet<Guid>();
        Collect(node, ids);
        return ids;
    }

    private static void Collect(JsonNode? node, HashSet<Guid> ids)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var (name, child) in obj)
                {
                    if (string.Equals(name, RecordIdProperty, StringComparison.OrdinalIgnoreCase)
                        && child is JsonValue value
                        && value.TryGetValue<string>(out var text)
                        && Guid.TryParse(text, out var id))
                    {
                        ids.Add(id);
                    }
                    else
                    {
                        Collect(child, ids);
                    }
                }

                break;
            case JsonArray array:
                foreach (var item in array)
                {
                    Collect(item, ids);
                }

                break;
        }
    }
}
