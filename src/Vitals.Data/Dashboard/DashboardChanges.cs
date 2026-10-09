using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Records;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Templates;

namespace Vitals.Data.Dashboard;

/// <summary>
/// What a person's change to a record was, in a few words, from the audit events one save wrote ("Recently updated by
/// you"): "Created", "Changed Identity and Certificates and secrets", "Marked as reviewed", "Added KB-0031",
/// "Uploaded runbook.pdf". A record's own event speaks for the save; a change to its fields is told by their sections'
/// titles, its columns as Identity (as the edit page groups them).
/// </summary>
public static class DashboardChanges
{
    /// <summary>The columns of a record the edit page shows in its Identity section.</summary>
    private static readonly HashSet<string> Identity = new(StringComparer.Ordinal)
    {
        "name", "shortDescription", "aliases", "typeCode", "classCode", "ownerName", "ownerEmail",
    };

    private static readonly HashSet<string> Place = new(StringComparer.Ordinal) { "parentComponentId", "sortOrder" };

    /// <param name="events">The events of one save of one record by one person.</param>
    /// <param name="layout">The record's layout now, for its sections' titles (null when it can't be read).</param>
    /// <param name="entryNumbers">Knowledge entries' numbers by id, for those still there.</param>
    public static string Describe(IReadOnlyList<AuditEventEntity> events, EffectiveLayout? layout, IReadOnlyDictionary<Guid, long> entryNumbers)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(entryNumbers);
        var change = events
            .OrderBy(e => e.EntityType is AuditEntityTypes.System or AuditEntityTypes.Component ? 0 : 1)
            .ThenBy(e => e.Id)
            .FirstOrDefault();
        if (change is null)
        {
            return "Changed";
        }

        var changes = Parse(change.Changes);
        return (change.EntityType, change.Action) switch
        {
            (_, AuditAction.Review) => "Marked as reviewed",
            (AuditEntityTypes.System or AuditEntityTypes.Component, AuditAction.Create) => "Created",
            (AuditEntityTypes.System or AuditEntityTypes.Component, AuditAction.UpgradeTemplate) => "Moved to its template’s new version",
            (AuditEntityTypes.System or AuditEntityTypes.Component, AuditAction.Restore) => "Restored",
            (AuditEntityTypes.System or AuditEntityTypes.Component, AuditAction.Archive) => "Archived",
            (AuditEntityTypes.System or AuditEntityTypes.Component, _) => RecordChange(changes, layout),
            (AuditEntityTypes.KnowledgeEntry, var action) => $"{Verb(action, "Added", "Deleted", "Changed")} {EntryNumber(change, changes, entryNumbers)}".TrimEnd(),
            (AuditEntityTypes.Link, var action) => $"{Verb(action, "Added", "Removed", "Changed")} a link",
            (AuditEntityTypes.Attachment, var action) => $"{Verb(action, "Uploaded", "Deleted", "Changed")} {Text(changes, "fileName") ?? "a file"}",
            (AuditEntityTypes.SecretValue, AuditAction.Delete) => "Cleared a secret’s value",
            (AuditEntityTypes.SecretValue, _) => "Stored a secret’s value",
            _ => "Changed",
        };
    }

    /// <summary>Each record's layout, so a change to its fields can be told by their sections' titles; none for a record that can't be read.</summary>
    public static async Task<Dictionary<Guid, EffectiveLayout>> LayoutsAsync(VitalsDbContext db, IEnumerable<Guid> recordIds, CancellationToken cancellationToken)
    {
        var ids = recordIds.Distinct().ToList();
        var documents = await db.Records
            .AsNoTracking()
            .Where(r => ids.Contains(r.Id))
            .Select(r => new { r.Id, r.TemplateId, r.TemplateVersion, r.Document })
            .ToListAsync(cancellationToken);
        var definitions = new Dictionary<(Guid, int), string?>();
        foreach (var (templateId, version) in documents.Select(d => (d.TemplateId, d.TemplateVersion)).Distinct())
        {
            definitions[(templateId, version)] = await db.TemplateVersions
                .AsNoTracking()
                .Where(v => v.TemplateId == templateId && v.Version == version)
                .Select(v => v.Definition)
                .SingleOrDefaultAsync(cancellationToken);
        }

        var layouts = new Dictionary<Guid, EffectiveLayout>();
        foreach (var d in documents)
        {
            try
            {
                if (definitions[(d.TemplateId, d.TemplateVersion)] is { } definition)
                {
                    layouts[d.Id] = EffectiveLayout.Build(TemplateDefinitionJson.Deserialize(definition), RecordDocument.FromJson(d.Document));
                }
            }
            catch (System.Text.Json.JsonException)
            {
                // Said without its sections' titles.
            }
        }

        return layouts;
    }

    private static string Verb(AuditAction action, string created, string deleted, string updated) => action switch
    {
        AuditAction.Create => created,
        AuditAction.Delete => deleted,
        _ => updated,
    };

    /// <summary>"Changed Identity, Vendor and Certificates and secrets", the sections in the record's order.</summary>
    private static string RecordChange(JsonObject changes, EffectiveLayout? layout)
    {
        var parts = new List<string>();
        if (changes.Any(c => Identity.Contains(c.Key)))
        {
            parts.Add("Identity");
        }

        if (changes["document"] is JsonObject document)
        {
            var keys = (document["values"] as JsonObject)?.Select(v => v.Key).ToHashSet(StringComparer.Ordinal) ?? [];
            var sections = layout?.Sections
                .Where(s => s.Fields.Any(f => keys.Contains(f.Definition.Key)))
                .Select(s => s.Section.Title)
                .ToList() ?? [];
            var known = layout?.AllFields.Select(f => f.Definition.Key).ToHashSet(StringComparer.Ordinal) ?? [];
            parts.AddRange(sections.Where(title => !parts.Contains(title)));
            if (keys.Any(k => !known.Contains(k)) || document.ContainsKey("extraSections") || document.ContainsKey("extraFields"))
            {
                parts.Add("its own fields");
            }
        }

        if (changes.ContainsKey("nextReviewDue") || changes.ContainsKey("lastReviewedAt"))
        {
            parts.Add("the review date");
        }

        if (parts.Count > 0)
        {
            return $"Changed {Join(parts)}";
        }

        return changes.Any(c => Place.Contains(c.Key)) ? "Moved" : "Changed";
    }

    private static string Join(List<string> parts) => parts.Count == 1
        ? parts[0]
        : $"{string.Join(", ", parts.SkipLast(1))} and {parts[^1]}";

    private static string EntryNumber(AuditEventEntity change, JsonObject changes, IReadOnlyDictionary<Guid, long> numbers)
    {
        var number = changes["number"] is JsonObject pair ? Long(pair["new"]) ?? Long(pair["old"]) : null;
        if (number is null && Guid.TryParse(change.EntityId, out var id) && numbers.TryGetValue(id, out var stored))
        {
            number = stored;
        }

        return number is { } n ? KnowledgeEntryService.FormatNumber(n) : "a knowledge entry";
    }

    private static long? Long(JsonNode? node) => node is JsonValue value && value.TryGetValue<long>(out var number) ? number : null;

    private static string? Text(JsonObject changes, string property) =>
        changes[property] is JsonObject pair && (pair["new"] ?? pair["old"]) is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static JsonObject Parse(string json)
    {
        try
        {
            return JsonNode.Parse(json) as JsonObject ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
