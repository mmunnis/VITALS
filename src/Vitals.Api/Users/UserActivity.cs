using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Vitals.Api.Contracts;
using Vitals.Core.Export;
using Vitals.Core.Fields;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Dashboard;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Lookups;
using Vitals.Data.Records;
using Vitals.Data.Settings;

namespace Vitals.Api.Users;

/// <summary>
/// What an account did, from the audit log (the admin screens spec, 3.2 "Recent activity"), and the email address its
/// records suggest for an account without one (3.7). A save that wrote several events (a record and its parts, an
/// account and its roles, a lookup list's values) is one change: the record's or the account's own event speaks for it.
/// Each change says what it was about in the words the screens use; the full history view is sub-project 6.
/// </summary>
public sealed class UserActivity(VitalsDbContext db, UserManager<VitalsUser> users)
{
    public const int MaxTake = 100;

    /// <summary>The settings a change to the Settings row names, by their key.</summary>
    private static readonly Dictionary<string, string> SettingNames = new(StringComparer.Ordinal)
    {
        [SettingsService.OrganizationNameKey] = "Organization name",
        [SettingsService.DefaultReviewCycleDaysKey] = "Default review cycle",
        [SettingsService.PublicAddressKey] = "Public address",
        [SettingsService.ExpiryReminderWindowsKey] = "Reminder windows",
        [SettingsService.SignInRetentionDaysKey] = "Keep sign-in activity for",
        [ExportThemeService.ThemeKey] = "Export theme",
        [Data.Reminders.ReminderSettingsService.SettingsKey] = "Reminder settings",
        [Data.Reminders.ReminderSettingsService.PasswordKey] = "Reminder settings",
        [SignInSettingsService.SettingsKey] = "Sign-in settings",
        [SignInSettingsService.SecretKey] = "Sign-in settings",
    };

    /// <summary>The settings in the order the Settings page and the admin pages show them.</summary>
    private static readonly string[] SettingOrder =
    [
        SettingsService.OrganizationNameKey,
        SettingsService.DefaultReviewCycleDaysKey,
        SettingsService.PublicAddressKey,
        SettingsService.ExpiryReminderWindowsKey,
        SettingsService.SignInRetentionDaysKey,
        ExportThemeService.ThemeKey,
        Data.Reminders.ReminderSettingsService.SettingsKey,
        Data.Reminders.ReminderSettingsService.PasswordKey,
        SignInSettingsService.SettingsKey,
        SignInSettingsService.SecretKey,
    ];

    private static readonly Dictionary<string, string> CategoryNames = new(StringComparer.Ordinal)
    {
        [LookupCategories.SystemType] = "System types",
        [LookupCategories.SystemClass] = "System classes",
        [LookupCategories.Environment] = "Environments",
        [LookupCategories.LinkType] = "Link types",
    };

    private static readonly Dictionary<string, string> EntryParts = new(StringComparer.Ordinal)
    {
        ["title"] = "Title",
        ["symptoms"] = "Symptoms",
        ["cause"] = "Cause",
        ["solution"] = "Solution",
        ["tags"] = "Tags",
    };

    /// <summary>The account's last <paramref name="take"/> changes (1 to 100), newest first.</summary>
    public async Task<OperationResult<IReadOnlyList<UserActivityResponse>>> RecentAsync(Guid userId, int take, CancellationToken cancellationToken = default)
    {
        if (take is < 1 or > MaxTake)
        {
            return OperationResult<IReadOnlyList<UserActivityResponse>>.Invalid("take", $"Use a number from 1 to {MaxTake}.");
        }

        if (!await db.Users.AnyAsync(u => u.Id == userId, cancellationToken))
        {
            return OperationResult<IReadOnlyList<UserActivityResponse>>.NotFound(UserAdministration.NotFoundMessage);
        }

        // Most saves write a few events: twenty for each change asked for fills the page. A save cut short by the limit
        // (the last one read, when the limit was reached) is left out rather than shown in part.
        var limit = take * 20;
        // Changes only (sub-project 7, choice 13): the account's sign-ins and sign-outs are in the audit log.
        var events = await db.AuditEvents
            .AsNoTracking()
            .Where(e => e.UserId == userId)
            .Where(AuditActions.IsChange)
            .OrderByDescending(e => e.At)
            .ThenByDescending(e => e.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);
        var saves = events
            .GroupBy(e => (e.At, Key: e.RecordId?.ToString() ?? Family(e.EntityType)))
            .Select(g => g.ToList())
            .ToList();
        if (events.Count == limit && saves.Count > 1)
        {
            saves.RemoveAt(saves.Count - 1);
        }

        // Identity saves an account and its roles one after the other: the roles' save joins the account's.
        var changes = new List<List<AuditEventEntity>>();
        foreach (var save in saves)
        {
            if (changes.Count > 0 && changes[^1] is var newer && Family(save[0].EntityType) == AuditEntityTypes.User
                && newer.All(e => e.EntityType == AuditEntityTypes.UserRole) && AccountOf(newer[0]) == AccountOf(save[0])
                && newer[0].At - save[0].At < TimeSpan.FromSeconds(10))
            {
                newer.AddRange(save);
                continue;
            }

            changes.Add(save);
        }

        changes = changes
            .Take(take)
            .Select(g => g.OrderBy(e => Primary(e.EntityType)).ThenBy(e => e.Id).ToList())
            .ToList();

        var recordIds = changes.SelectMany(c => c).Select(e => e.RecordId).OfType<Guid>().ToHashSet();
        var linkTargets = changes.SelectMany(c => c).Where(e => e.EntityType == AuditEntityTypes.Link).Select(e => Guid.TryParse(Text(Parse(e.Changes), "toRecordId"), out var to) ? to : Guid.Empty);
        var records = await RecordsAsync(recordIds.Concat(linkTargets).ToHashSet(), cancellationToken);
        var layouts = await DashboardChanges.LayoutsAsync(db, recordIds, cancellationToken);
        var entryIds = changes.SelectMany(c => c).Where(e => e.EntityType == AuditEntityTypes.KnowledgeEntry).Select(e => Guid.TryParse(e.EntityId, out var id) ? id : Guid.Empty).ToList();
        var entries = await db.KnowledgeEntries.AsNoTracking().Where(k => entryIds.Contains(k.Id)).ToDictionaryAsync(k => k.Id, k => (k.Number, k.Title), cancellationToken);
        var linkTypes = await db.LookupValues.AsNoTracking().Where(l => l.Category == LookupCategories.LinkType).ToDictionaryAsync(l => l.Code, l => l.Label, StringComparer.OrdinalIgnoreCase, cancellationToken);
        var lookupIds = changes.SelectMany(c => c).Where(e => e.EntityType == AuditEntityTypes.LookupValue).Select(e => Guid.TryParse(e.EntityId, out var id) ? id : Guid.Empty).ToList();
        var categories = await db.LookupValues.AsNoTracking().Where(l => lookupIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id, l => l.Category, cancellationToken);
        var accountIds = changes.SelectMany(c => c).Where(e => e.EntityType == AuditEntityTypes.User).Select(e => Guid.TryParse(e.EntityId, out var id) ? id : Guid.Empty).ToList();
        var accounts = await db.Users.AsNoTracking().Where(u => accountIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => (u.DisplayName, u.UserName), cancellationToken);
        var templateIds = changes.SelectMany(c => c).Where(e => e.EntityType is AuditEntityTypes.Template or AuditEntityTypes.TemplateVersion or AuditEntityTypes.TemplateDraft).Select(e => Guid.TryParse(e.EntityId.Split('/')[0], out var id) ? id : Guid.Empty).ToList();
        var templates = await db.Templates.AsNoTracking().Where(t => templateIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);
        var numbers = entries.ToDictionary(e => e.Key, e => e.Value.Number);

        UserActivityRecordResponse? RecordOf(Guid? id) => id is { } recordId && records.TryGetValue(recordId, out var record) ? record : null;

        UserActivityResponse Describe(List<AuditEventEntity> group)
        {
            var e = group[0];
            var json = Parse(e.Changes);
            var record = RecordOf(e.RecordId);
            switch (e.EntityType)
            {
                case AuditEntityTypes.System or AuditEntityTypes.Component:
                    return new(e.At, e.Action, e.EntityType, record, null, null, RecordDetail(group, json, layouts.GetValueOrDefault(e.RecordId ?? Guid.Empty), numbers, templates));
                case AuditEntityTypes.KnowledgeEntry:
                {
                    var id = Guid.TryParse(e.EntityId, out var entryId) ? entryId : Guid.Empty;
                    var number = entries.TryGetValue(id, out var stored) ? stored.Number : Long(json, "number");
                    var title = entries.TryGetValue(id, out stored) ? stored.Title : Text(json, "title");
                    var subject = number is { } n ? $"{KnowledgeEntryService.FormatNumber(n)} {title}".TrimEnd() : title ?? "A knowledge entry";
                    var parts = e.Action == AuditAction.Update ? json.Select(c => EntryParts.GetValueOrDefault(c.Key)).OfType<string>().ToList() : [];
                    return new(e.At, e.Action, e.EntityType, record, subject, e.EntityId, parts.Count > 0 ? string.Join(", ", parts) : null);
                }

                case AuditEntityTypes.Attachment:
                    return new(e.At, e.Action, e.EntityType, record, Text(json, "fileName") ?? "A file", null, null);
                case AuditEntityTypes.Link:
                {
                    var to = Guid.TryParse(Text(json, "toRecordId"), out var target) ? RecordOf(target) : null;
                    var label = Text(json, "linkTypeCode") is { } code ? linkTypes.GetValueOrDefault(code, code) : "links to";
                    return new(e.At, e.Action, e.EntityType, record, $"{record?.Name ?? "A record"} {label.ToLowerInvariant()} {to?.Name ?? "a record"}", null, null);
                }

                case AuditEntityTypes.SecretValue:
                    return new(e.At, e.Action, e.EntityType, record, Text(json, "name"), null, null);
                case AuditEntityTypes.Review:
                    return new(e.At, e.Action, e.EntityType, record, null, null, Text(json, "note"));
                case AuditEntityTypes.ReminderAcknowledgement:
                    return new(e.At, e.Action, e.EntityType, record, "A reminder", null, Text(json, "note"));
                case AuditEntityTypes.User or AuditEntityTypes.UserRole:
                {
                    var account = group.FirstOrDefault(x => x.EntityType == AuditEntityTypes.User) ?? e;
                    var accountId = Guid.TryParse(account.EntityId.Split('/')[0], out var found) ? found : Guid.Empty;
                    var name = accounts.TryGetValue(accountId, out var known) ? known : (Text(Parse(account.Changes), "displayName") ?? "An account", null);
                    var roles = group.Where(x => x.EntityType == AuditEntityTypes.UserRole).Select(x => Text(Parse(x.Changes), "role")).OfType<string>().ToList();
                    var detail = account.Action switch
                    {
                        AuditAction.Create when roles.Count > 0 => Auth.Roles.Ordered(roles).Last(),
                        AuditAction.Link or AuditAction.Unlink => Text(Parse(account.Changes), "email"),
                        _ => null,
                    };
                    return new(e.At, account.EntityType == AuditEntityTypes.User ? account.Action : AuditAction.Update, AuditEntityTypes.User, null, name.Item1, name.Item2, detail);
                }

                case AuditEntityTypes.Setting:
                {
                    // In the order the Settings page shows them, so a save of several says them the same way each time.
                    var settings = group.OrderBy(x => Array.IndexOf(SettingOrder, x.EntityId) is var i and >= 0 ? i : SettingOrder.Length).ThenBy(x => x.EntityId, StringComparer.Ordinal).ToList();
                    var names = settings.Select(x => SettingNames.GetValueOrDefault(x.EntityId, x.EntityId)).Distinct().ToList();
                    var first = settings[0];
                    return new(first.At, first.Action, e.EntityType, null, string.Join(" and ", names), first.EntityId, SettingDetail(first.EntityId, Parse(first.Changes)));
                }

                case AuditEntityTypes.LookupValue:
                {
                    var category = group.Select(x => categories.TryGetValue(Guid.TryParse(x.EntityId, out var id) ? id : Guid.Empty, out var c) ? c : Text(Parse(x.Changes), "category")).OfType<string>().FirstOrDefault();
                    return new(e.At, group.All(x => x.Action == e.Action) ? e.Action : AuditAction.Update, e.EntityType, null, category is null ? "A lookup list" : CategoryNames.GetValueOrDefault(category, category), category, null);
                }

                case AuditEntityTypes.Template or AuditEntityTypes.TemplateVersion or AuditEntityTypes.TemplateDraft:
                {
                    // A template's own event speaks for its save; a draft alone was discarded, and says so as itself.
                    var templateId = Guid.TryParse(e.EntityId.Split('/')[0], out var id) ? id : Guid.Empty;
                    var name = templates.GetValueOrDefault(templateId) ?? Text(json, "name") ?? "A template";
                    var version = group.FirstOrDefault(x => x.EntityType == AuditEntityTypes.TemplateVersion);
                    var kind = e.EntityType == AuditEntityTypes.TemplateDraft ? AuditEntityTypes.TemplateDraft : AuditEntityTypes.Template;
                    return new(e.At, e.Action, kind, null, name, templateId.ToString(), version is null ? null : $"Version {version.EntityId.Split('/')[1]}");
                }

                case AuditEntityTypes.BulkExport:
                    return new(e.At, e.Action, e.EntityType, null, "Bulk export", null, FormatLabel(Text(json, "format")));
                default:
                    return new(e.At, e.Action, e.EntityType, record, null, null, null);
            }
        }

        return OperationResult<IReadOnlyList<UserActivityResponse>>.Ok(changes.Select(Describe).ToList());
    }

    /// <summary>
    /// For an account without an email address: the address its active records give for the account's name, as owner or
    /// internal support contact (the one most records give), unless another account has it. Nothing for an account that
    /// has one.
    /// </summary>
    public async Task<OperationResult<SuggestedEmailResponse>> SuggestedEmailAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, cancellationToken) is not { } user)
        {
            return OperationResult<SuggestedEmailResponse>.NotFound(UserAdministration.NotFoundMessage);
        }

        var none = new SuggestedEmailResponse(null, []);
        var name = user.DisplayName.Trim();
        if (!string.IsNullOrEmpty(user.Email) || name.Length == 0)
        {
            return OperationResult<SuggestedEmailResponse>.Ok(none);
        }

        // Names are compared here, not in the database: SQLite ignores the case of ASCII letters only ("Émile").
        var found = await (
                from contact in db.RecordContacts.AsNoTracking()
                join record in db.Records on contact.RecordId equals record.Id
                join system in db.Records on contact.SystemId equals system.Id
                where contact.Email != null && contact.Name != null && contact.Role != RecordContactRole.External && !record.IsArchived
                select new { contact.Email, ContactName = contact.Name, record.Id, IsSystem = record.Id == system.Id, record.Name, SystemName = system.Name, contact.Role })
            .ToListAsync(cancellationToken);
        var best = found
            .Where(f => string.Equals(f.ContactName!.Trim(), name, StringComparison.OrdinalIgnoreCase) && Validators.IsEmail(f.Email!))
            .GroupBy(f => f.Email!)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key, StringComparer.Ordinal)
            .FirstOrDefault();
        if (best is null || await db.Users.AnyAsync(u => u.NormalizedEmail == users.NormalizeEmail(best.Key), cancellationToken))
        {
            return OperationResult<SuggestedEmailResponse>.Ok(none);
        }

        var records = best
            .GroupBy(f => f.Id)
            .Select(g => g.OrderBy(f => f.Role).First())
            .OrderBy(f => f.Role)
            .ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
            .Take(UserAdministration.MaxRecords)
            .Select(f => new SuggestedEmailRecordResponse(f.Id, f.IsSystem ? RecordKind.System : RecordKind.Component, f.Name, f.SystemName, f.Role))
            .ToList();
        return OperationResult<SuggestedEmailResponse>.Ok(new SuggestedEmailResponse(best.Key, records));
    }

    /// <summary>The events of one save, by their kind: account events with their roles, templates with their versions.</summary>
    private static string Family(string entityType) => entityType switch
    {
        AuditEntityTypes.UserRole => AuditEntityTypes.User,
        AuditEntityTypes.TemplateVersion or AuditEntityTypes.TemplateDraft => AuditEntityTypes.Template,
        _ => entityType,
    };

    /// <summary>The account an account's or a role's event is about.</summary>
    private static string AccountOf(AuditEventEntity e) => e.EntityId.Split('/')[0];

    /// <summary>Which event of a save speaks for it: the record's own, then the account's, then the rest.</summary>
    private static int Primary(string entityType) => entityType switch
    {
        AuditEntityTypes.System or AuditEntityTypes.Component => 0,
        AuditEntityTypes.Review => 1,
        AuditEntityTypes.User or AuditEntityTypes.Template => 2,
        _ => 3,
    };

    private static string? RecordDetail(List<AuditEventEntity> group, JsonObject changes, Core.Records.EffectiveLayout? layout, IReadOnlyDictionary<Guid, long> numbers, IReadOnlyDictionary<Guid, string> templates)
    {
        var e = group[0];
        switch (e.Action)
        {
            case AuditAction.Export:
                var format = FormatLabel(Text(changes, "format"));
                return Text(changes, "summary") == "on-call" ? $"On-call summary, {format}" : format;
            case AuditAction.Review:
                return group.Where(x => x.EntityType == AuditEntityTypes.Review).Select(x => Text(Parse(x.Changes), "note")).FirstOrDefault(note => note is not null);
            case AuditAction.UpgradeTemplate:
                var from = changes["templateVersion"]?["old"];
                var to = changes["templateVersion"]?["new"];
                var template = Guid.TryParse(Text(changes, "templateId"), out var id) ? templates.GetValueOrDefault(id) : null;
                return from is null || to is null ? null : $"{template ?? "Template"} v{from} to v{to}".TrimStart();
            case AuditAction.Update:
                var said = DashboardChanges.Describe(group, layout, numbers);
                return said.StartsWith("Changed ", StringComparison.Ordinal) ? said["Changed ".Length..] : said == "Moved" ? "Moved" : null;
            default:
                return null;
        }
    }

    private static string? SettingDetail(string key, JsonObject changes)
    {
        if (changes["value"]?["new"] is not JsonValue value || !value.TryGetValue<string>(out var json))
        {
            return null;
        }

        try
        {
            return key switch
            {
                SettingsService.DefaultReviewCycleDaysKey => $"{JsonSerializer.Deserialize<int>(json).ToString(CultureInfo.InvariantCulture)} days",
                SettingsService.OrganizationNameKey or SettingsService.PublicAddressKey => JsonSerializer.Deserialize<string>(json),
                _ => null,
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? FormatLabel(string? name) => ExportFormats.Parse(name) is { } format ? ExportFormats.Label(format) : null;

    private async Task<Dictionary<Guid, UserActivityRecordResponse>> RecordsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        var rows = await db.Records
            .AsNoTracking()
            .Where(r => ids.Contains(r.Id))
            .Select(r => new { r.Id, r.Name, r.IsArchived, SystemId = r is ComponentRecord ? ((ComponentRecord)r).SystemId : r.Id })
            .ToListAsync(cancellationToken);
        var systemIds = rows.Select(r => r.SystemId).Distinct().ToList();
        var systems = await db.Records.AsNoTracking().Where(r => systemIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, r => r.Name, cancellationToken);
        return rows.ToDictionary(
            r => r.Id,
            r => new UserActivityRecordResponse(r.Id, r.SystemId == r.Id ? RecordKind.System : RecordKind.Component, r.Name, r.SystemId, systems.GetValueOrDefault(r.SystemId, r.Name), r.IsArchived));
    }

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

    /// <summary>A property's new value (its old one when it was deleted), or a plain value as a reveal records it.</summary>
    private static string? Text(JsonObject changes, string property) => changes[property] switch
    {
        JsonObject pair when (pair["new"] ?? pair["old"]) is JsonValue value && value.TryGetValue<string>(out var text) => text,
        JsonObject pair when (pair["new"] ?? pair["old"]) is JsonValue value && value.TryGetValue<Guid>(out var guid) => guid.ToString(),
        JsonValue plain when plain.TryGetValue<string>(out var text) => text,
        _ => null,
    };

    private static long? Long(JsonObject changes, string property) =>
        changes[property] is JsonObject pair && (pair["new"] ?? pair["old"]) is JsonValue value && value.TryGetValue<long>(out var number) ? number : null;
}
