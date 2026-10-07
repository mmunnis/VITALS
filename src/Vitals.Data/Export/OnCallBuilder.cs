using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Export;
using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Links;
using Vitals.Data.Lookups;
using Vitals.Data.Records;
using Vitals.Data.Seeding;

namespace Vitals.Data.Export;

/// <summary>
/// Builds the on-call summary of a system or component (sub-project 3 spec 3c) with the on-call panel's rules (sub-project
/// 2 spec 3, the client's <c>records/on-call.ts</c> and <c>records/databases.ts</c>):
/// <list type="bullet">
/// <item>the production URL: the first server in <c>environments</c> in Production with an http or https address;</item>
/// <item>who to call: the support contacts with a name, in order; a component without any shows its system's;</item>
/// <item>the three newest knowledge entries (a system's components' included), each with its solution;</item>
/// <item>the certificates and secrets that have expired or expire within 30 days, or else the next one (none on an
/// archived record, which reminders leave out);</item>
/// <item>for a database server, where to connect and the systems that need its databases; for a database, its server's
/// host and the systems that need it (from the databases' "depends on" links).</item>
/// </list>
/// It reads the record through <see cref="RecordService"/>, as every record read does, so a secret's value is never
/// read. <see cref="AuditAsync"/> writes the <c>Export</c> audit event once the file is made.
/// </summary>
public sealed class OnCallBuilder(
    VitalsDbContext db,
    RecordService records,
    KnowledgeEntryService knowledge,
    LinkService links,
    FieldTypeRegistry registry,
    TimeProvider clock,
    ICurrentUser user)
{
    public const string EnvironmentsKey = "environments";

    public const string ContactsKey = "supportContacts";

    public async Task<OperationResult<OnCallSummary>> BuildAsync(Guid recordId, ExportFormat format, CancellationToken cancellationToken = default)
    {
        var read = await records.GetAsync(recordId, null, cancellationToken);
        if (!read.IsOk)
        {
            return OperationResult<OnCallSummary>.NotFound(read.Message!);
        }

        var record = read.Value;
        var now = clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(now);
        var isSystem = record.Kind == RecordKind.System;
        var system = !isSystem && record.SystemId is { } systemId && (await records.GetAsync(systemId, RecordKind.System, cancellationToken)) is { IsOk: true } found
            ? found.Value
            : null;
        var templates = await db.Templates.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);
        var isServer = isSystem && IsDatabaseServer(record.TemplateId, record.TemplateName);
        var isDatabase = !isSystem && IsDatabase(record.TemplateId, record.TemplateName);
        var type = record.TypeCode is null
            ? null
            : await db.LookupValues.AsNoTracking()
                .Where(l => l.Category == LookupCategories.SystemType && l.Code == record.TypeCode)
                .Select(l => l.Label)
                .FirstOrDefaultAsync(cancellationToken) ?? record.TypeCode;

        var ownContacts = Contacts(record.ReadValues[ContactsKey]);
        var useSystems = ownContacts.Count == 0 && system is not null;
        var ownerFrom = !isSystem && string.IsNullOrWhiteSpace(record.OwnerName) && !string.IsNullOrWhiteSpace(system?.OwnerName) ? system!.Name : null;

        var entries = (await knowledge.ListForRecordAsync(record.Id, includeComponents: true, cancellationToken)).Value ?? [];
        var context = ExportContext.For(today);
        var problems = entries
            .Take(OnCallSummary.ProblemCount)
            .Select(e => new OnCallProblem(e.DisplayNumber, e.Title, e.RecordName, e.CreatedAt, Inline(RichTextBlocks.Convert(e.Solution, context))))
            .ToList();

        var watched = record.IsArchived
            ? []
            : record.Expiring
                .Where(e => e.Kind != WatchKind.Date)
                .Select(e => new OnCallWatch(e.Kind == WatchKind.Certificate ? CardKind.Certificate : CardKind.Secret, e.Name, e.ExpiresOn, e.RecordId == record.Id ? null : e.RecordName))
                .ToList();
        var watch = watched.Where(w => w.ExpiresOn.DayNumber - today.DayNumber <= OnCallSummary.WatchDays).ToList();
        var next = watch.Count == 0 ? watched.Where(w => w.ExpiresOn.DayNumber - today.DayNumber > OnCallSummary.WatchDays).MinBy(w => w.ExpiresOn) : null;

        IReadOnlyList<OnCallSystem>? needs = null;
        if (isServer || isDatabase)
        {
            var databases = isServer
                ? record.Components.Where(c => IsDatabase(c.TemplateId, templates.GetValueOrDefault(c.TemplateId))).Select(c => (c.Id, c.Name)).ToList()
                : [(record.Id, record.Name)];
            needs = Needing((await links.ListForRecordAsync(record.Id, includeComponents: isServer, cancellationToken)).Value ?? [], databases, isServer);
        }

        var summary = new OnCallSummary
        {
            RecordId = record.Id,
            Name = record.Name,
            KindText = isServer ? "Database server" : isDatabase ? "Database" : isSystem ? "System" : "Component",
            IsSystem = isSystem,
            SystemName = record.SystemName,
            ShortDescription = record.ShortDescription,
            TypeLabel = type,
            OwnerName = ownerFrom is null ? record.OwnerName : system!.OwnerName,
            OwnerFrom = ownerFrom,
            ClassCode = isSystem ? record.ClassCode : system?.ClassCode,
            IsArchived = record.IsArchived,
            Facts = new ExportFacts(now, UserStamp.Name(user), new ExportOptions(format, false, false, false, false), record.UpdatedAt, record.UpdatedBy),
            ProductionUrl = ProductionUrl(record.ReadValues[EnvironmentsKey]),
            Connect = isServer ? ConnectTo(record, null) : isDatabase && system is not null ? ConnectTo(system, record) : null,
            NeedsTitle = needs is null ? null : isServer ? "Systems that need it" : "Required by",
            Needs = needs,
            Watch = watch,
            Next = next,
            Contacts = useSystems ? Contacts(system!.ReadValues[ContactsKey]) : ownContacts,
            ContactsFrom = useSystems ? system!.Name : null,
            Servers = Servers(record, context),
            ServersTitle = isServer ? "Servers" : "Environments",
            Problems = problems,
        };
        return OperationResult<OnCallSummary>.Ok(summary);
    }

    /// <summary>
    /// The Export audit event of an on-call summary: who exported which record's summary, in which format, under which
    /// file name. Written once the file has been made.
    /// </summary>
    public async Task AuditAsync(OnCallSummary summary, string fileName, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(summary);
        db.AuditEvents.Add(new AuditEventEntity
        {
            At = clock.GetUtcNow().UtcDateTime,
            UserId = user.UserId,
            UserName = UserStamp.Name(user),
            EntityType = summary.IsSystem ? AuditEntityTypes.System : AuditEntityTypes.Component,
            EntityId = summary.RecordId.ToString(),
            RecordId = summary.RecordId,
            Action = AuditAction.Export,
            Changes = new JsonObject
            {
                ["summary"] = "on-call",
                ["format"] = ExportFormats.Name(summary.Facts.Options.Format),
                ["fileName"] = fileName,
            }.ToJsonString(),
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>A database server: a system on the seeded Database server template, or one an administrator named so.</summary>
    public static bool IsDatabaseServer(Guid templateId, string? templateName) => templateId == SeededTemplates.DatabaseServerId || templateName == "Database server";

    /// <summary>A database: a component on the seeded Database template, or one an administrator named so.</summary>
    public static bool IsDatabase(Guid templateId, string? templateName) => templateId == SeededTemplates.DatabaseId || templateName == "Database";

    /// <summary>The contacts with a name, in order.</summary>
    private static List<OnCallContact> Contacts(JsonNode? value) =>
        (value as JsonArray ?? [])
            .Where(c => Str(c, "name") is { Length: > 0 })
            .Select(c => new OnCallContact(Str(c, "name")!, Str(c, "role"), Str(c, "phone"), ContactFieldType.Reach(c), ContactFieldType.IsInternal(c)))
            .ToList();

    /// <summary>The first server in Production whose address is http or https.</summary>
    private static OnCallLink? ProductionUrl(JsonNode? servers)
    {
        foreach (var server in servers as JsonArray ?? [])
        {
            if (string.Equals(Str(server, "environment"), "Production", StringComparison.OrdinalIgnoreCase)
                && Str(server, "url") is { Length: > 0 } url
                && ExportValues.SafeHref(url) is { } href && !href.StartsWith("mailto:", StringComparison.Ordinal))
            {
                return new OnCallLink(href, url.Trim());
            }
        }

        return null;
    }

    /// <summary>The record's servers as the full export shows them: the environments field's table.</summary>
    private TableBlock? Servers(RecordDetails record, ExportContext context)
    {
        var field = record.Layout.AllFields.FirstOrDefault(f => f.Definition.Key == EnvironmentsKey);
        return field is not null && registry.TryGet(field.Definition.Type, out var type)
            ? type.Export(record.ReadValues[EnvironmentsKey], field.Definition, context).OfType<TableBlock>().FirstOrDefault()
            : null;
    }

    /// <summary>
    /// Where to connect (the client's <c>connectTo</c>): the server's generic host name, with its first instance; for a
    /// database, its system's host (as the record page shows it, whatever the system's template), then the database's
    /// name and instance. A port is a number or text; any other value is left out.
    /// </summary>
    private static OnCallConnect? ConnectTo(RecordDetails server, RecordDetails? database)
    {
        if (Str(server.ReadValues, "genericHostName") is not { Length: > 0 } host)
        {
            return null;
        }

        var instances = (server.ReadValues["instances"] as JsonArray ?? [])
            .Select(row => (Name: Str(row, "instance"), Port: Port(row)))
            .Where(i => i.Name is { Length: > 0 })
            .ToList();
        if (database is null)
        {
            var first = instances.FirstOrDefault();
            return new OnCallConnect(host, "Generic host name." + (first.Name is null ? string.Empty : $" Instance {first.Name}{(string.IsNullOrEmpty(first.Port) ? string.Empty : $" on port {first.Port}")}."));
        }

        var note = $"Generic host name of {server.Name}.";
        if (Str(database.ReadValues, "databaseName") is { Length: > 0 } name)
        {
            var instance = Str(database.ReadValues, "instance");
            var port = instances.FirstOrDefault(i => string.Equals(i.Name, instance, StringComparison.OrdinalIgnoreCase)).Port;
            note += $" Database {name}" + (instance is { Length: > 0 } ? $", instance {instance}{(string.IsNullOrEmpty(port) ? string.Empty : $", port {port}")}" : string.Empty) + ".";
        }

        return new OnCallConnect(host, note);
    }

    /// <summary>
    /// The systems that need the databases (the client's <c>needingSystems</c>): each record with a "depends on" link to
    /// one of them, a component counting for its system, by name.
    /// </summary>
    private static List<OnCallSystem> Needing(IReadOnlyList<RecordLinkView> views, List<(Guid Id, string Name)> databases, bool server)
    {
        var systems = new Dictionary<Guid, (string Name, string? ClassCode, List<string> Through, List<string> Components)>();
        foreach (var (id, name) in databases)
        {
            foreach (var view in views.Where(v => v.RecordId == id && v.Direction == LinkDirection.Incoming && string.Equals(v.LinkTypeCode, "depends-on", StringComparison.OrdinalIgnoreCase)))
            {
                var component = view.OtherRecordKind == RecordKind.Component;
                var systemId = component ? view.OtherRecordSystemId : view.OtherRecordId;
                var systemName = component ? view.OtherRecordSystemName : view.OtherRecordName;
                if (systemId is not { } key || systemName is null)
                {
                    continue;
                }

                if (!systems.TryGetValue(key, out var entry))
                {
                    entry = (systemName, view.OtherRecordClassCode, [], []);
                    systems[key] = entry;
                }

                if (!entry.Through.Contains(name))
                {
                    entry.Through.Add(name);
                }

                if (component && !entry.Components.Contains(view.OtherRecordName))
                {
                    entry.Components.Add(view.OtherRecordName);
                }
            }
        }

        return systems.Values
            .OrderBy(s => s.Name, StringComparer.CurrentCulture)
            .Select(s => new OnCallSystem(s.Name, s.ClassCode, server ? $"through {Listed(s.Through.Select(t => $"the {t}").ToList())}" : s.Components.Count > 0 ? $"and its {Listed(s.Components)}" : null))
            .ToList();
    }

    /// <summary>A text member of an object value, or null when it is missing or blank.</summary>
    /// <summary>An instance's port, a number or text as the client shows it; anything else (true, a list) is no port.</summary>
    private static string? Port(JsonNode? row) =>
        row is JsonObject o && o["port"] is JsonValue v && v.GetValueKind() == JsonValueKind.Number ? v.ToJsonString() : Str(row, "port");

    private static string? Str(JsonNode? value, string property) =>
        value is JsonObject o && o[property] is JsonValue v && v.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text) ? text.Trim() : null;

    /// <summary>"a", "a and b", "a, b and c".</summary>
    private static string Listed(IReadOnlyList<string> names) =>
        names.Count <= 1 ? names.FirstOrDefault() ?? string.Empty : $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}";

    /// <summary>
    /// A solution as one run of text, for the summary's "Fix": paragraphs and quotes one after another, list items
    /// numbered or bulleted in line, code as code, rich text's own headings in bold. Pictures are left out.
    /// </summary>
    internal static IReadOnlyList<ExportInline> Inline(IReadOnlyList<ExportBlock> blocks)
    {
        var inlines = new List<ExportInline>();
        void Space()
        {
            if (inlines.Count > 0)
            {
                inlines.Add(new TextRun(" "));
            }
        }

        void Add(ExportBlock block)
        {
            switch (block)
            {
                case ParagraphBlock paragraph:
                    Space();
                    inlines.AddRange(paragraph.Inlines.Select(i => i is LineBreak ? new TextRun(" ") : i));
                    break;
                case HeadingBlock heading:
                    Space();
                    inlines.Add(new TextRun(heading.Text, TextStyle.Bold));
                    break;
                case CodeBlock code:
                    Space();
                    inlines.Add(new TextRun(string.Join(" ", code.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)), TextStyle.Code));
                    break;
                case QuoteBlock quote:
                    quote.Blocks.ToList().ForEach(Add);
                    break;
                case ListBlock list:
                    for (var i = 0; i < list.Items.Count; i++)
                    {
                        Space();
                        inlines.Add(new TextRun(list.Ordered ? $"{i + 1}." : "•"));
                        list.Items[i].ToList().ForEach(Add);
                    }

                    break;
            }
        }

        foreach (var block in blocks)
        {
            Add(block);
        }

        return inlines;
    }
}
