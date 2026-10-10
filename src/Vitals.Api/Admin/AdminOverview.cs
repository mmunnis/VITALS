using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Vitals.Api.Audit;
using Vitals.Api.Contracts;
using Vitals.Api.Users;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Lookups;
using Vitals.Data.Reminders;
using Vitals.Data.Settings;

namespace Vitals.Api.Admin;

/// <summary>
/// The Administration overview (the admin screens spec, 3.1, and its approved sample): for each admin page, what it holds
/// now and its last change from the audit log, said in a few words ("Grace Liu’s account was created", "System classes",
/// "Accent colour", "Reminders turned on").
/// </summary>
public sealed class AdminOverview(
    VitalsDbContext db,
    UserAdministration accounts,
    SettingsService settings,
    ExportThemeService theme,
    ReminderSettingsService reminders,
    ReminderLog log,
    SignInSettingsService signIn,
    SignInStatus signInStatus,
    AuditNames names,
    TimeProvider clock)
{
    private static readonly string[] GeneralSettings =
    [
        SettingsService.OrganizationNameKey, SettingsService.DefaultReviewCycleDaysKey, SettingsService.PublicAddressKey, SettingsService.ExpiryReminderWindowsKey,
        SettingsService.SignInRetentionDaysKey,
    ];

    private static readonly Dictionary<string, string> SettingNames = new(StringComparer.Ordinal)
    {
        [SettingsService.OrganizationNameKey] = "Organization name",
        [SettingsService.DefaultReviewCycleDaysKey] = "Default review cycle",
        [SettingsService.PublicAddressKey] = "Public address",
        [SettingsService.ExpiryReminderWindowsKey] = "Reminder windows",
        [SettingsService.SignInRetentionDaysKey] = "Keep sign-in activity for",
    };

    /// <summary>The export theme's parts as its page names them.</summary>
    private static readonly (string Key, string Name)[] ThemeParts =
    [
        ("organizationName", "Organization"), ("logo", "Logo"), ("accent", "Accent colour"), ("headingFont", "Fonts"), ("bodyFont", "Fonts"),
        ("footerLine", "Footer line"), ("paper", "Paper"),
    ];

    /// <summary>The reminder settings' parts as their page names them (whether they are on is said on its own).</summary>
    private static readonly (string Key, string Name)[] ReminderParts =
    [
        ("smtpHost", "Mail relay"), ("smtpPort", "Mail relay"), ("smtpSecurity", "Mail relay"), ("smtpUserName", "Mail relay"),
        ("senderName", "Sender"), ("senderAddress", "Sender"), ("runAt", "Run time"), ("overdueRepeatDays", "Overdue reviews"),
    ];

    /// <summary>The sign-in settings' parts as their page names them (the mode is said on its own).</summary>
    private static readonly (string Key, string Name)[] SignInParts =
    [
        ("tenantId", "Tenant ID"), ("tenantName", "Tenant name"), ("clientId", "Client ID"), ("allowedGroups", "Allowed groups"),
    ];

    private static readonly Dictionary<string, string> CategoryNames = new(StringComparer.Ordinal)
    {
        [LookupCategories.SystemType] = "System types",
        [LookupCategories.SystemClass] = "System classes",
        [LookupCategories.Environment] = "Environments",
        [LookupCategories.LinkType] = "Link types",
    };

    public async Task<AdminOverviewResponse> GetAsync(CancellationToken cancellationToken = default)
    {
        var users = await db.Users.AsNoTracking().Select(u => new { u.Id, u.UserName, u.DisplayName, u.Email, u.IsActive }).ToListAsync(cancellationToken);
        var withoutEmail = users
            .Where(u => u.IsActive && string.IsNullOrEmpty(u.Email))
            .OrderBy(u => u.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select(u => new OverviewAccountResponse(u.Id, u.UserName!, u.DisplayName))
            .ToList();
        var userChange = await LastAccountChangeAsync(cancellationToken);
        var usersResponse = new OverviewUsersResponse(
            users.Count,
            users.Count(u => u.IsActive),
            await accounts.AdministratorsAsync(cancellationToken),
            withoutEmail,
            userChange is null ? null : Change(userChange, AccountWhat(userChange, users.ToDictionary(u => u.Id.ToString(), u => u.DisplayName))));

        var values = await db.LookupValues.AsNoTracking().Select(l => new { l.Id, l.Category, l.IsActive }).ToListAsync(cancellationToken);
        var lookupChange = await LastAsync([AuditEntityTypes.LookupValue], null, cancellationToken);
        var lookups = new OverviewLookupsResponse(
            LookupCategories.All.Count,
            values.Count,
            values.Count(v => !v.IsActive),
            lookupChange is null ? null : Change(lookupChange, LookupWhat(lookupChange, values.ToDictionary(v => v.Id.ToString(), v => v.Category))));

        var templates = await db.Templates.AsNoTracking().Select(t => new { t.Id, t.Name, t.CurrentVersion, t.IsArchived }).ToListAsync(cancellationToken);
        var current = templates.ToDictionary(t => t.Id, t => t.CurrentVersion);
        var versions = await db.Records.AsNoTracking().Where(r => !r.IsArchived).Select(r => new { r.TemplateId, r.TemplateVersion }).ToListAsync(cancellationToken);
        var templateChange = await LastAsync([AuditEntityTypes.Template, AuditEntityTypes.TemplateVersion, AuditEntityTypes.TemplateDraft], null, cancellationToken);
        var templatesResponse = new OverviewTemplatesResponse(
            templates.Count(t => !t.IsArchived && t.CurrentVersion > 0),
            versions.Count(v => current.TryGetValue(v.TemplateId, out var newest) && v.TemplateVersion < newest),
            templateChange is null ? null : Change(templateChange, TemplateWhat(templateChange, templates.ToDictionary(t => t.Id.ToString(), t => t.Name))));

        var general = await settings.GetAsync(cancellationToken);
        var settingsChange = await LastAsync([AuditEntityTypes.Setting], GeneralSettings, cancellationToken);
        var settingsResponse = new OverviewSettingsResponse(
            general.Values.OrganizationName,
            general.Values.DefaultReviewCycleDays,
            general.Values.PublicAddress,
            settingsChange is null ? null : Change(settingsChange, Said(Names(settingsChange.Select(e => e.EntityId).OrderBy(k => Array.IndexOf(GeneralSettings, k)).Select(k => SettingNames[k])).ToList())));

        var exportTheme = (await theme.GetAsync(cancellationToken)).Theme;
        var themeChange = await LastAsync([AuditEntityTypes.Setting], [ExportThemeService.ThemeKey], cancellationToken);
        var themeResponse = new OverviewExportThemeResponse(
            exportTheme.Accent,
            exportTheme.Paper,
            themeChange is null ? null : Change(themeChange, PartsWhat(themeChange[0], ThemeParts) ?? "Export theme"));

        var reminderSettings = await reminders.GetAsync(cancellationToken);
        var reminderChange = await LastAsync([AuditEntityTypes.Setting], [ReminderSettingsService.SettingsKey, ReminderSettingsService.PasswordKey], cancellationToken);
        var remindersResponse = new OverviewRemindersResponse(
            reminderSettings.Values.Enabled,
            ReminderStatusResponse.From(await log.StatusAsync(cancellationToken)),
            reminderChange is null ? null : Change(reminderChange, ReminderWhat(reminderChange)));

        var signInSettings = await signIn.GetAsync(cancellationToken);
        var status = await signInStatus.GetAsync(cancellationToken);
        var signInChange = await LastAsync([AuditEntityTypes.Setting], [SignInSettingsService.SettingsKey, SignInSettingsService.SecretKey], cancellationToken);
        var signInResponse = new OverviewSignInResponse(
            signInSettings.Values.Mode,
            status.Accounts.Count,
            status.Accounts.Count(a => a.Linked),
            status.LastMicrosoftSignIn,
            signInChange is null ? null : Change(signInChange, SignInWhat(signInChange)));

        return new AdminOverviewResponse(usersResponse, signInResponse, lookups, templatesResponse, settingsResponse, themeResponse, remindersResponse, await AuditAsync(general.Values.SignInRetentionDays, cancellationToken), clock.GetUtcNow().UtcDateTime);
    }

    /// <summary>The Audit log's readouts (choice 8) and its newest change.</summary>
    private async Task<OverviewAuditResponse> AuditAsync(int keptDays, CancellationToken cancellationToken)
    {
        var week = clock.GetUtcNow().UtcDateTime.AddDays(-7);
        var local = clock.GetLocalNow();
        var today = new DateTimeOffset(local.Date, local.Offset).UtcDateTime;
        var events = db.AuditEvents.AsNoTracking();
        var changes = events.Where(AuditActions.IsChange).Where(e => e.Action != AuditAction.Prune);
        var (newest, _) = await AuditSaves.PageAsync(changes, null, 1, cancellationToken);
        var named = newest.Count > 0 ? await names.ReadAsync(newest[0], [newest[0][0].UserId], cancellationToken) : null;
        return new OverviewAuditResponse(
            await AuditSaves.CountAsync(changes.Where(e => e.At >= week), cancellationToken),
            await events.CountAsync(e => e.Action == AuditAction.SignIn && e.At >= today, cancellationToken),
            await events.CountAsync(e => (e.Action == AuditAction.WrongPassword || e.Action == AuditAction.SignInRefused || (e.Action == AuditAction.Lockout && !e.Changes.Contains("\"already\""))) && e.At >= week, cancellationToken),
            await events.CountAsync(e => e.Action == AuditAction.Lockout && !e.Changes.Contains("\"already\"") && e.At >= week, cancellationToken),
            keptDays,
            named is null ? null : new AuditSaveResponse(newest[0][0].At, newest[0][0].UserId, newest[0][0].UserName, [.. newest[0].Select(e => named.Event(e))]),
            named?.Records ?? [],
            named?.Accounts ?? []);
    }

    /// <summary>The events of the newest save among these entity types (and, for settings, these keys): the save's events share its moment.</summary>
    private async Task<List<AuditEventEntity>?> LastAsync(string[] entityTypes, string[]? keys, CancellationToken cancellationToken)
    {
        var events = db.AuditEvents.AsNoTracking().Where(e => entityTypes.Contains(e.EntityType));
        if (keys is not null)
        {
            events = events.Where(e => keys.Contains(e.EntityId));
        }

        var newest = await events.OrderByDescending(e => e.At).Select(e => (DateTime?)e.At).FirstOrDefaultAsync(cancellationToken);
        return newest is { } at ? await events.Where(e => e.At == at).OrderBy(e => e.Id).ToListAsync(cancellationToken) : null;
    }

    /// <summary>
    /// The newest change someone made to an account (VITALS's own, such as a lockout after wrong passwords, aren't
    /// counted). Identity saves an account and then its roles: a roles' save just after the account's (within 10
    /// seconds) is the same change.
    /// </summary>
    private async Task<List<AuditEventEntity>?> LastAccountChangeAsync(CancellationToken cancellationToken)
    {
        var recent = await db.AuditEvents
            .AsNoTracking()
            .Where(e => (e.EntityType == AuditEntityTypes.User || e.EntityType == AuditEntityTypes.UserRole) && e.UserId != null && e.Action != AuditAction.Link)
            .Where(AuditActions.IsChange)
            .OrderByDescending(e => e.At)
            .ThenBy(e => e.Id)
            .Take(20)
            .ToListAsync(cancellationToken);
        if (recent.Count == 0)
        {
            return null;
        }

        var save = recent.Where(e => e.At == recent[0].At).ToList();
        var account = save[0].EntityId.Split('/')[0];
        if (save.All(e => e.EntityType == AuditEntityTypes.UserRole)
            && recent.FirstOrDefault(e => e.EntityType == AuditEntityTypes.User && e.EntityId == account && save[0].At - e.At < TimeSpan.FromSeconds(10)) is { } user)
        {
            save.Insert(0, user);
        }

        return save;
    }

    private static OverviewChangeResponse Change(List<AuditEventEntity> save, string what) => new(save[0].At, save[0].UserId, save[0].UserName, what);

    /// <summary>"Grace Liu’s account was created", "… password was reset", "… was deactivated", "… was reactivated", "… account was changed".</summary>
    private static string AccountWhat(List<AuditEventEntity> save, Dictionary<string, string> names)
    {
        var e = save.FirstOrDefault(x => x.EntityType == AuditEntityTypes.User) ?? save[0];
        var name = names.GetValueOrDefault(e.EntityId.Split('/')[0]) ?? "An account";
        var changes = Parse(e.Changes);
        var active = changes["isActive"]?["new"] is JsonValue value && value.TryGetValue<bool>(out var isActive) ? isActive : (bool?)null;
        return (e.EntityType, e.Action, active) switch
        {
            (AuditEntityTypes.User, AuditAction.Create, _) => $"{name}’s account was created",
            (AuditEntityTypes.User, AuditAction.PasswordReset, _) => $"{name}’s password was reset",
            (AuditEntityTypes.User, AuditAction.Unlink, _) => $"{name} was unlinked from Microsoft",
            (AuditEntityTypes.User, _, false) => $"{name} was deactivated",
            (AuditEntityTypes.User, _, true) => $"{name} was reactivated",
            (AuditEntityTypes.User, _, _) when changes.ContainsKey("password") => $"{name} changed their password",
            (AuditEntityTypes.UserRole, _, _) => $"{name}’s role was changed",
            _ => $"{name}’s account was changed",
        };
    }

    private static string LookupWhat(List<AuditEventEntity> save, Dictionary<string, string> categories)
    {
        var category = save.Select(e => categories.GetValueOrDefault(e.EntityId) ?? Text(Parse(e.Changes), "category")).OfType<string>().FirstOrDefault();
        return category is null ? "A lookup list" : CategoryNames.GetValueOrDefault(category, category);
    }

    /// <summary>"Interface v2" for a version published, "Interface’s draft was discarded", or the template's name.</summary>
    private static string TemplateWhat(List<AuditEventEntity> save, Dictionary<string, string> names)
    {
        var version = save.FirstOrDefault(e => e.EntityType == AuditEntityTypes.TemplateVersion);
        var e = version ?? save[0];
        var id = e.EntityId.Split('/')[0];
        var name = names.GetValueOrDefault(id) ?? "A template";
        if (version is not null)
        {
            return $"{name} v{version.EntityId.Split('/')[1]}";
        }

        return save.Any(x => x.EntityType == AuditEntityTypes.TemplateDraft) ? $"{name}’s draft was discarded" : name;
    }

    private static string ReminderWhat(List<AuditEventEntity> save)
    {
        if (save.FirstOrDefault(e => e.EntityId == ReminderSettingsService.SettingsKey) is { } row)
        {
            var (before, after) = Values(row);
            if (Read(before, "enabled") != Read(after, "enabled"))
            {
                return Read(after, "enabled") == "true" ? "Reminders turned on" : "Reminders turned off";
            }

            if (PartsWhat(row, ReminderParts) is { } parts)
            {
                return parts;
            }
        }

        return save.Any(e => e.EntityId == ReminderSettingsService.PasswordKey) ? "Mail relay password" : "Reminder settings";
    }

    /// <summary>"Sign-in mode set to Hybrid", or the parts that changed ("Client ID and Client secret").</summary>
    private static string SignInWhat(List<AuditEventEntity> save)
    {
        var names = new List<string>();
        if (save.FirstOrDefault(e => e.EntityId == SignInSettingsService.SettingsKey) is { } row)
        {
            var (before, after) = Values(row);
            if (Read(before, "mode") != Read(after, "mode") && after["mode"]?.GetValue<string>() is { } mode)
            {
                return $"Sign-in mode set to {(mode == nameof(AuthMode.Sso) ? "SSO only" : mode)}";
            }

            names.AddRange(Names(SignInParts.Where(p => Read(before, p.Key) != Read(after, p.Key)).Select(p => p.Name)));
        }

        if (save.Any(e => e.EntityId == SignInSettingsService.SecretKey))
        {
            names.Add("Client secret");
        }

        return names.Count == 0 ? "Sign-in settings" : Said(names);
    }

    /// <summary>The parts of a JSON setting whose values differ between its old and new value, by name, once each.</summary>
    private static string? PartsWhat(AuditEventEntity row, (string Key, string Name)[] parts)
    {
        var (before, after) = Values(row);
        var changed = Names(parts.Where(p => Read(before, p.Key) != Read(after, p.Key)).Select(p => p.Name)).ToList();
        return changed.Count == 0 ? null : Said(changed);
    }

    private static IEnumerable<string> Names(IEnumerable<string> names) => names.Distinct(StringComparer.Ordinal);

    /// <summary>"Accent colour", "Fonts and Paper", "Organization name, Default review cycle and Reminder windows".</summary>
    private static string Said(List<string> names) =>
        names.Count == 1 ? names[0] : $"{string.Join(", ", names.SkipLast(1))} and {names[^1]}";

    /// <summary>A setting's stored JSON before and after the change (an empty object when there was none).</summary>
    private static (JsonObject Before, JsonObject After) Values(AuditEventEntity row)
    {
        var changes = Parse(row.Changes);
        return (Json(Text(changes, "value", "old")), Json(Text(changes, "value", "new")));
    }

    private static string? Read(JsonObject value, string key) => value[key]?.ToJsonString();

    private static JsonObject Json(string? text)
    {
        try
        {
            return text is null ? [] : JsonNode.Parse(text) as JsonObject ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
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

    private static string? Text(JsonObject changes, string property, string? side = null) =>
        changes[property] is JsonObject pair && (side is null ? pair["new"] ?? pair["old"] : pair[side]) is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
}
