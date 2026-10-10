using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Core;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Lookups;
using Vitals.Data.Records;

namespace Vitals.Api.Audit;

/// <summary>
/// Names what a page of audit events is about (sub-project 7): the records, accounts, templates, lookup values,
/// knowledge entries and files it names, as they are now (or as the event recorded them, when they are gone), and the
/// fields a record's events changed, labelled from the template version in force when each was saved (spec 3.1),
/// falling back to the record's own fields and then to the key.
/// </summary>
public sealed class AuditNames(VitalsDbContext db)
{
    private static readonly string[] RecordTypes = [AuditEntityTypes.System, AuditEntityTypes.Component];

    /// <summary>Everything <see cref="Named.Event"/> needs to describe <paramref name="events"/>, read in a few queries.</summary>
    public async Task<Named> ReadAsync(IReadOnlyCollection<AuditEventEntity> events, IEnumerable<Guid?> actors, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(events);
        var changes = events.ToDictionary(e => e.Id, e => Parse(e.Changes));

        // Records: whose events these are, what links point at, where components were placed, and their systems.
        var recordIds = events.Select(e => e.RecordId).OfType<Guid>()
            .Concat(events.Where(e => e.EntityType == AuditEntityTypes.Link).SelectMany(e => Guids(changes[e.Id], "toRecordId", "fromRecordId")))
            .Concat(events.Where(e => RecordTypes.Contains(e.EntityType)).SelectMany(e => Guids(changes[e.Id], "parentComponentId")))
            .Concat(events.Where(e => RecordTypes.Contains(e.EntityType)).SelectMany(e => LinkedRecords(changes[e.Id])))
            .ToHashSet();
        var systems = await db.Records.OfType<SystemRecord>().AsNoTracking().Where(r => recordIds.Contains(r.Id))
            .Select(r => new RecordRow(r.Id, RecordKind.System, r.Name, null, r.IsArchived, r.TemplateId, r.TemplateVersion, r.Document)).ToListAsync(cancellationToken);
        var components = await db.Records.OfType<ComponentRecord>().AsNoTracking().Where(r => recordIds.Contains(r.Id))
            .Select(r => new RecordRow(r.Id, RecordKind.Component, r.Name, r.SystemId, r.IsArchived, r.TemplateId, r.TemplateVersion, r.Document)).ToListAsync(cancellationToken);
        var records = systems.Concat(components).ToDictionary(r => r.Id);
        var missingSystems = components.Select(c => c.SystemId!.Value).Where(id => !records.ContainsKey(id)).ToHashSet();
        var systemNames = (await db.Records.OfType<SystemRecord>().AsNoTracking().Where(r => missingSystems.Contains(r.Id)).Select(r => new { r.Id, r.Name }).ToListAsync(cancellationToken))
            .ToDictionary(r => r.Id, r => r.Name);
        foreach (var system in systems)
        {
            systemNames[system.Id] = system.Name;
        }

        // Accounts: who made each save, and the accounts the events are about.
        var accountIds = actors.OfType<Guid>()
            .Concat(events.Where(e => e.EntityType is AuditEntityTypes.User or AuditEntityTypes.UserRole).Select(e => Guid.TryParse(e.EntityId.Split('/')[0], out var id) ? id : Guid.Empty))
            .Where(id => id != Guid.Empty)
            .ToHashSet();
        var users = await db.Users.AsNoTracking().Where(u => accountIds.Contains(u.Id)).Select(u => new { u.Id, u.DisplayName, u.UserName, u.Email, u.IsActive }).ToListAsync(cancellationToken);
        var roles = (await (from userRole in db.UserRoles.AsNoTracking()
                            join role in db.Roles.AsNoTracking() on userRole.RoleId equals role.Id
                            where accountIds.Contains(userRole.UserId)
                            select new { userRole.UserId, role.Name }).ToListAsync(cancellationToken))
            .ToLookup(r => r.UserId, r => r.Name);
        var accounts = users.ToDictionary(
            u => u.Id,
            u => new AuditAccountRefResponse(u.Id, u.DisplayName, u.UserName!, u.Email, Roles.Ordered(roles[u.Id]).LastOrDefault(), u.IsActive));

        // Templates, lookup values, knowledge entries and files, by id.
        var templateIds = events.Where(e => e.EntityType is AuditEntityTypes.Template or AuditEntityTypes.TemplateVersion or AuditEntityTypes.TemplateDraft)
            .Select(e => Guid.TryParse(e.EntityId.Split('/')[0], out var id) ? id : Guid.Empty)
            .Concat(records.Values.Select(r => r.TemplateId))
            .ToHashSet();
        var templates = await db.Templates.AsNoTracking().Where(t => templateIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);
        var lookupIds = IdsOf(events, AuditEntityTypes.LookupValue);
        var lookups = await db.LookupValues.AsNoTracking().Where(l => lookupIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id, l => (l.Category, l.Code, l.Label), cancellationToken);
        var linkTypes = await db.LookupValues.AsNoTracking().Where(l => l.Category == LookupCategories.LinkType).ToDictionaryAsync(l => l.Code, l => l.Label, StringComparer.OrdinalIgnoreCase, cancellationToken);
        var entryIds = IdsOf(events, AuditEntityTypes.KnowledgeEntry);
        var entries = await db.KnowledgeEntries.AsNoTracking().Where(k => entryIds.Contains(k.Id)).ToDictionaryAsync(k => k.Id, k => (k.Number, k.Title), cancellationToken);
        var fileIds = IdsOf(events, AuditEntityTypes.Attachment);
        var files = await db.Attachments.AsNoTracking().Where(a => fileIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.FileName, cancellationToken);

        // The template version each record was on over time: its creation and each upgrade say which.
        var labelled = events.Where(e => e.RecordId is not null && (RecordTypes.Contains(e.EntityType) || e.EntityType == AuditEntityTypes.SecretValue))
            .Select(e => e.RecordId!.Value).ToHashSet();
        var moves = (await db.AuditEvents.AsNoTracking()
                .Where(e => (e.EntityType == AuditEntityTypes.System || e.EntityType == AuditEntityTypes.Component) && e.RecordId != null && labelled.Contains(e.RecordId.Value)
                    && (e.Action == AuditAction.Create || e.Action == AuditAction.UpgradeTemplate))
                .Select(e => new { e.RecordId, e.At, e.Changes })
                .ToListAsync(cancellationToken))
            .Select(m => (RecordId: m.RecordId!.Value, m.At, Pair: Parse(m.Changes)["templateVersion"] as JsonObject, TemplateId: Text(Parse(m.Changes), "templateId")))
            .Where(m => m.Pair is not null)
            .GroupBy(m => m.RecordId)
            .ToDictionary(g => g.Key, g => g.OrderBy(m => m.At).Select(m => new VersionMove(m.At, Int(m.Pair!["old"]), Int(m.Pair!["new"]), Guid.TryParse(m.TemplateId, out var t) ? t : null)).ToList());

        var named = new Named(records, systemNames, accounts, templates, lookups, linkTypes, entries, files, changes, moves);
        var wanted = new HashSet<(Guid, int)>();
        foreach (var e in events.Where(e => e.RecordId is { } id && labelled.Contains(id)))
        {
            if (named.VersionOf(e) is { } inForce)
            {
                wanted.Add((inForce.TemplateId, inForce.Version));
                if (inForce.From is { } from)
                {
                    wanted.Add((inForce.TemplateId, from));
                }
            }
        }

        var wantedTemplates = wanted.Select(w => w.Item1).ToHashSet();
        var definitions = (await db.TemplateVersions.AsNoTracking().Where(v => wantedTemplates.Contains(v.TemplateId)).Select(v => new { v.TemplateId, v.Version, v.Definition }).ToListAsync(cancellationToken))
            .Where(v => wanted.Contains((v.TemplateId, v.Version)))
            .ToDictionary(v => (v.TemplateId, v.Version), v => Layout(v.Definition));
        named.Definitions = definitions;
        return named;
    }

    private static HashSet<Guid> IdsOf(IEnumerable<AuditEventEntity> events, string entityType) =>
        events.Where(e => e.EntityType == entityType).Select(e => Guid.TryParse(e.EntityId, out var id) ? id : Guid.Empty).ToHashSet();

    /// <summary>A template version's fields (with the core ones), by key, in the order a record shows them.</summary>
    private static Dictionary<string, FieldLabel> Layout(string definition)
    {
        try
        {
            var template = JsonSerializer.Deserialize<TemplateDefinition>(definition, VitalsJson.Options) ?? new TemplateDefinition();
            var layout = EffectiveLayout.Build(template, new RecordDocument());
            var order = 0;
            return layout.Sections
                .SelectMany(s => s.Fields.Select(f => (s.Section, f.Definition)))
                .ToDictionary(x => x.Definition.Key, x => new FieldLabel(x.Definition.Label, x.Section.Title, x.Definition.Type, x.Definition.Settings, order++), StringComparer.Ordinal);
        }
        catch (JsonException)
        {
            return [];
        }
    }

    internal static JsonObject Parse(string changes)
    {
        try
        {
            return JsonNode.Parse(changes) as JsonObject ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>A value an event recorded: a pair's new value (or its old one, for something deleted), or a plain value.</summary>
    internal static JsonNode? Value(JsonObject changes, string name) =>
        changes[name] is JsonObject pair && (pair.ContainsKey("new") || pair.ContainsKey("old")) ? pair["new"] ?? pair["old"] : changes[name];

    internal static string? Text(JsonObject changes, string name) =>
        Value(changes, name) is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static int? Int(JsonNode? node) => node is JsonValue value && value.TryGetValue<int>(out var number) ? number : null;

    /// <summary>The records a record's link fields point at, before and after (so a reference is said by its name).</summary>
    private static IEnumerable<Guid> LinkedRecords(JsonObject changes)
    {
        foreach (var (_, pair) in changes["document"]?["values"] as JsonObject ?? [])
        {
            foreach (var side in new[] { pair?["old"], pair?["new"] })
            {
                var items = side is JsonArray list ? list.OfType<JsonObject>() : side is JsonObject one ? [one] : [];
                foreach (var item in items)
                {
                    if (item["recordId"] is JsonValue value && value.TryGetValue<string>(out var text) && Guid.TryParse(text, out var id))
                    {
                        yield return id;
                    }
                }
            }
        }
    }

    private static IEnumerable<Guid> Guids(JsonObject changes, params string[] names)
    {
        foreach (var name in names)
        {
            var pair = changes[name] as JsonObject;
            foreach (var node in pair is null ? [changes[name]] : new[] { pair["old"], pair["new"] })
            {
                if (node is JsonValue value && value.TryGetValue<string>(out var text) && Guid.TryParse(text, out var id))
                {
                    yield return id;
                }
            }
        }
    }

    internal sealed record RecordRow(Guid Id, RecordKind Kind, string Name, Guid? SystemId, bool IsArchived, Guid TemplateId, int TemplateVersion, string Document);

    internal sealed record VersionMove(DateTime At, int? Old, int? New, Guid? TemplateId);

    internal sealed record FieldLabel(string Label, string? Section, string Type, JsonObject? Settings, int Order);

    /// <summary>The template version in force for an event, and for an upgrade the one before.</summary>
    public sealed record InForce(Guid TemplateId, int Version, int? From);

    /// <summary>What a page of events names, and how to describe each event.</summary>
    public sealed class Named
    {
        private readonly Dictionary<Guid, RecordRow> _records;
        private readonly Dictionary<Guid, string> _systemNames;
        private readonly Dictionary<Guid, AuditAccountRefResponse> _accounts;
        private readonly Dictionary<Guid, string> _templates;
        private readonly Dictionary<Guid, (string Category, string Code, string Label)> _lookups;
        private readonly Dictionary<string, string> _linkTypes;
        private readonly Dictionary<Guid, (long Number, string Title)> _entries;
        private readonly Dictionary<Guid, string> _files;
        private readonly Dictionary<Guid, JsonObject> _changes;
        private readonly Dictionary<Guid, List<VersionMove>> _moves;

        internal Named(
            Dictionary<Guid, RecordRow> records,
            Dictionary<Guid, string> systemNames,
            Dictionary<Guid, AuditAccountRefResponse> accounts,
            Dictionary<Guid, string> templates,
            Dictionary<Guid, (string Category, string Code, string Label)> lookups,
            Dictionary<string, string> linkTypes,
            Dictionary<Guid, (long Number, string Title)> entries,
            Dictionary<Guid, string> files,
            Dictionary<Guid, JsonObject> changes,
            Dictionary<Guid, List<VersionMove>> moves)
        {
            _records = records;
            _systemNames = systemNames;
            _accounts = accounts;
            _templates = templates;
            _lookups = lookups;
            _linkTypes = linkTypes;
            _entries = entries;
            _files = files;
            _changes = changes;
            _moves = moves;
        }

        internal Dictionary<(Guid, int), Dictionary<string, FieldLabel>> Definitions { get; set; } = [];

        /// <summary>The records the page names, as they are now.</summary>
        public IReadOnlyList<AuditRecordRefResponse> Records =>
            [.. _records.Values.Select(r => new AuditRecordRefResponse(r.Id, r.Kind, r.Name, r.SystemId, r.SystemId is { } s ? _systemNames.GetValueOrDefault(s) : null, r.IsArchived))];

        /// <summary>The accounts the page names, as they are now.</summary>
        public IReadOnlyList<AuditAccountRefResponse> Accounts => [.. _accounts.Values];

        /// <summary>An event, described.</summary>
        public AuditSaveEventResponse Event(AuditEventEntity e, HistoryKind? kind = null)
        {
            var changes = _changes[e.Id];
            var inForce = VersionOf(e);
            var template = RecordTypes.Contains(e.EntityType) && inForce is not null
                ? new AuditTemplateResponse(inForce.TemplateId, _templates.GetValueOrDefault(inForce.TemplateId, "A template"), inForce.Version, inForce.From)
                : null;
            return new AuditSaveEventResponse(e.Id, e.EntityType, e.EntityId, e.RecordId, e.Action, AuditAreas.Of(e.EntityType, e.Action), What(e), changes, Fields(e, changes, inForce), template, kind);
        }

        /// <summary>The template version in force when <paramref name="e"/> was saved, for a record's own event or a secret's.</summary>
        public InForce? VersionOf(AuditEventEntity e)
        {
            if (e.RecordId is not { } recordId || !_records.TryGetValue(recordId, out var record))
            {
                return null;
            }

            var moves = _moves.GetValueOrDefault(recordId) ?? [];
            var templateId = moves.Select(m => m.TemplateId).OfType<Guid>().FirstOrDefault(record.TemplateId);
            if (e.Action == AuditAction.UpgradeTemplate && RecordTypes.Contains(e.EntityType) && moves.FirstOrDefault(m => m.At == e.At) is { New: { } upgraded } move)
            {
                return new InForce(templateId, upgraded, move.Old);
            }

            if (moves.LastOrDefault(m => m.At <= e.At && m.New is not null) is { New: { } was })
            {
                return new InForce(templateId, was, null);
            }

            return moves.FirstOrDefault(m => m.At > e.At && m.Old is not null) is { Old: { } before }
                ? new InForce(templateId, before, null)
                : new InForce(templateId, record.TemplateVersion, null);
        }

        /// <summary>The name of what an event changed.</summary>
        public string What(AuditEventEntity e)
        {
            var changes = _changes[e.Id];
            var record = e.RecordId is { } id ? _records.GetValueOrDefault(id) : null;
            switch (e.EntityType)
            {
                case AuditEntityTypes.System or AuditEntityTypes.Component:
                    return record?.Name ?? Text(changes, "name") ?? (e.EntityType == AuditEntityTypes.System ? "A system" : "A component");
                case AuditEntityTypes.KnowledgeEntry:
                {
                    var found = Guid.TryParse(e.EntityId, out var entryId) && _entries.TryGetValue(entryId, out var entry) ? entry : ((long Number, string Title)?)null;
                    var number = found?.Number ?? (Value(changes, "number") is JsonValue n && n.TryGetValue<long>(out var recorded) ? recorded : (long?)null);
                    var title = found?.Title ?? Text(changes, "title");
                    return number is { } kb ? $"{KnowledgeEntryService.FormatNumber(kb)} {title}".TrimEnd() : title ?? "A knowledge entry";
                }

                case AuditEntityTypes.Attachment:
                    return (Guid.TryParse(e.EntityId, out var fileId) ? _files.GetValueOrDefault(fileId) : null) ?? Text(changes, "fileName") ?? "A file";
                case AuditEntityTypes.Link:
                {
                    var from = Guid.TryParse(Text(changes, "fromRecordId"), out var f) ? _records.GetValueOrDefault(f)?.Name : null;
                    var to = Guid.TryParse(Text(changes, "toRecordId"), out var t) ? _records.GetValueOrDefault(t)?.Name : null;
                    var type = Text(changes, "linkTypeCode") is { } code ? _linkTypes.GetValueOrDefault(code, code) : "links to";
                    return $"{from ?? "A record"} {type.ToLowerInvariant()} {to ?? "a record"}";
                }

                case AuditEntityTypes.SecretValue:
                    return SecretName(e, changes, record) ?? "A secret";
                case AuditEntityTypes.Review or AuditEntityTypes.ReminderAcknowledgement:
                    return record?.Name ?? "A record";
                case AuditEntityTypes.Template or AuditEntityTypes.TemplateDraft:
                    return TemplateName(e.EntityId) ?? Text(changes, "name") ?? "A template";
                case AuditEntityTypes.TemplateVersion:
                    return $"{TemplateName(e.EntityId) ?? "A template"} v{e.EntityId.Split('/').ElementAtOrDefault(1)}";
                case AuditEntityTypes.LookupValue:
                {
                    var (category, code, label) = Guid.TryParse(e.EntityId, out var lookupId) && _lookups.TryGetValue(lookupId, out var value)
                        ? value
                        : (Text(changes, "category") ?? string.Empty, Text(changes, "code") ?? string.Empty, Text(changes, "label") ?? Text(changes, "code") ?? "A value");
                    return $"{AuditWords.CategoryNames.GetValueOrDefault(category, category)}: {label}".TrimStart(':', ' ');
                }

                case AuditEntityTypes.Setting:
                    return AuditWords.SettingNames.GetValueOrDefault(e.EntityId, e.EntityId);
                case AuditEntityTypes.User or AuditEntityTypes.UserRole:
                    return Guid.TryParse(e.EntityId.Split('/')[0], out var accountId) && _accounts.TryGetValue(accountId, out var account)
                        ? account.DisplayName
                        : Text(changes, "displayName") ?? Text(changes, "userName") ?? "An account";
                case AuditEntityTypes.SignIn:
                    return Text(changes, "typed") is { } typed && Value(changes, "length") is JsonValue length && length.TryGetValue<int>(out var characters)
                        ? AuditWords.Typed(typed, characters)
                        : Text(changes, "email") ?? "No account";
                case AuditEntityTypes.BulkExport:
                    return "Every system";
                case AuditEntityTypes.AuditLog:
                    return e.Action == AuditAction.Prune ? "Sign-in activity" : "The audit log";
                default:
                    return e.EntityId;
            }
        }

        private string? TemplateName(string entityId) => Guid.TryParse(entityId.Split('/')[0], out var id) ? _templates.GetValueOrDefault(id) : null;

        /// <summary>A secret's name: what a reveal recorded, else its description in the record now.</summary>
        private static string? SecretName(AuditEventEntity e, JsonObject changes, RecordRow? record)
        {
            if (Text(changes, "name") is { } recorded)
            {
                return recorded;
            }

            if (record is null || Text(changes, "fieldKey") is not { } key || Text(changes, "itemId") is not { } itemId)
            {
                return null;
            }

            var value = RecordDocument.FromJson(record.Document).Values[key];
            var items = value is JsonArray list ? list.OfType<JsonObject>() : value is JsonObject single ? [single] : [];
            return items.FirstOrDefault(i => string.Equals(Text(i, "id"), itemId, StringComparison.OrdinalIgnoreCase)) is { } item ? Text(item, "name") : null;
        }

        /// <summary>The fields a record's event (or a secret's) names, labelled, in the record's order.</summary>
        private IReadOnlyList<AuditFieldResponse> Fields(AuditEventEntity e, JsonObject changes, InForce? inForce)
        {
            List<string> keys;
            if (RecordTypes.Contains(e.EntityType))
            {
                keys = (changes["document"]?["values"] as JsonObject)?.Select(v => v.Key).ToList() ?? [];
            }
            else if (e.EntityType == AuditEntityTypes.SecretValue && Text(changes, "fieldKey") is { } fieldKey)
            {
                keys = [fieldKey];
            }
            else
            {
                return [];
            }

            if (keys.Count == 0)
            {
                return [];
            }

            var after = inForce is null ? null : Definitions.GetValueOrDefault((inForce.TemplateId, inForce.Version));
            var before = inForce?.From is { } from ? Definitions.GetValueOrDefault((inForce.TemplateId, from)) : null;
            var own = OwnFields(e, changes);
            return keys
                .Select(key =>
                {
                    var label = after?.GetValueOrDefault(key) ?? before?.GetValueOrDefault(key) ?? own.GetValueOrDefault(key);
                    return (Order: label?.Order ?? int.MaxValue, Field: new AuditFieldResponse(
                        key,
                        label?.Label ?? key,
                        label?.Section,
                        label?.Type ?? "unknown",
                        label?.Settings,
                        before?.ContainsKey(key) ?? false,
                        after?.ContainsKey(key) ?? false));
                })
                .OrderBy(x => x.Order)
                .ThenBy(x => x.Field.Label, StringComparer.OrdinalIgnoreCase)
                .Select(x => x.Field)
                .ToList();
        }

        /// <summary>The record's own fields: those the event's document recorded, then those the record has now.</summary>
        private Dictionary<string, FieldLabel> OwnFields(AuditEventEntity e, JsonObject changes)
        {
            var own = new Dictionary<string, FieldLabel>(StringComparer.Ordinal);
            var sections = new Dictionary<string, string>(StringComparer.Ordinal);
            var definitions = new List<FieldDefinition>();
            void Add(JsonNode? fields, JsonNode? extraSections)
            {
                try
                {
                    definitions.AddRange(fields?.Deserialize<List<FieldDefinition>>(VitalsJson.Options) ?? []);
                    foreach (var section in extraSections?.Deserialize<List<SectionDefinition>>(VitalsJson.Options) ?? [])
                    {
                        sections.TryAdd(section.Key, section.Title);
                    }
                }
                catch (JsonException)
                {
                    // Said by its key.
                }
            }

            var document = changes["document"] as JsonObject;
            Add(document?["extraFields"]?["new"], document?["extraSections"]?["new"]);
            Add(document?["extraFields"]?["old"], document?["extraSections"]?["old"]);
            if (e.RecordId is { } id && _records.TryGetValue(id, out var record))
            {
                var now = RecordDocument.FromJson(record.Document);
                definitions.AddRange(now.ExtraFields.Where(f => f is not null));
                foreach (var section in now.ExtraSections.Where(s => s is not null))
                {
                    sections.TryAdd(section.Key, section.Title);
                }
            }

            foreach (var field in definitions.Where(f => f?.Key is not null))
            {
                own.TryAdd(field.Key, new FieldLabel(field.Label, sections.GetValueOrDefault(field.Section) ?? CoreSection(field.Section), field.Type, field.Settings, int.MaxValue - 1));
            }

            return own;
        }

        private static string? CoreSection(string key) => CoreFields.CreateSections().FirstOrDefault(s => s.Key == key)?.Title;
    }
}
