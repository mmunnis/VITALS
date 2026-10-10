using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Lookups;
using Vitals.Data.Reminders;
using Vitals.Data.Settings;

namespace Vitals.Api.Audit;

/// <summary>The words the audit log's CSV and its names use, as the screens say them (the audit history spec, 3.2).</summary>
public static class AuditWords
{
    /// <summary>Each setting by the name its page gives it.</summary>
    public static IReadOnlyDictionary<string, string> SettingNames { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [SettingsService.OrganizationNameKey] = "Organization name",
        [SettingsService.DefaultReviewCycleDaysKey] = "Default review cycle",
        [SettingsService.PublicAddressKey] = "Public address",
        [SettingsService.ExpiryReminderWindowsKey] = "Reminder windows",
        [SettingsService.SignInRetentionDaysKey] = "Keep sign-in activity for",
        [ExportThemeService.ThemeKey] = "Export theme",
        [ReminderSettingsService.SettingsKey] = "Reminder settings",
        [ReminderSettingsService.PasswordKey] = "Reminder settings",
        [SignInSettingsService.SettingsKey] = "Sign-in settings",
        [SignInSettingsService.SecretKey] = "Sign-in settings",
    };

    /// <summary>Each lookup list by its name on the Lookups page.</summary>
    public static IReadOnlyDictionary<string, string> CategoryNames { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [LookupCategories.SystemType] = "System types",
        [LookupCategories.SystemClass] = "System classes",
        [LookupCategories.Environment] = "Environments",
        [LookupCategories.LinkType] = "Link types",
    };

    /// <summary>The Area filter's names.</summary>
    public static string Area(AuditArea area) => area switch
    {
        AuditArea.Records => "Records",
        AuditArea.Templates => "Templates",
        AuditArea.Users => "Users and roles",
        AuditArea.Lookups => "Lookups",
        AuditArea.Settings => "Settings",
        AuditArea.SignIn => "Sign-in",
        _ => "Exports",
    };

    /// <summary>What an event did, in a word or two.</summary>
    public static string Action(AuditAction action) => action switch
    {
        AuditAction.Create => "Created",
        AuditAction.Update => "Changed",
        AuditAction.Delete => "Deleted",
        AuditAction.Reveal => "Viewed a secret",
        AuditAction.Review => "Marked reviewed",
        AuditAction.UpgradeTemplate => "Upgraded the template",
        AuditAction.Archive => "Archived",
        AuditAction.Restore => "Restored",
        AuditAction.PasswordReset => "Reset a password",
        AuditAction.Export => "Exported",
        AuditAction.Publish => "Published",
        AuditAction.Link => "Linked to Microsoft",
        AuditAction.Unlink => "Unlinked from Microsoft",
        AuditAction.SignIn => "Signed in",
        AuditAction.SignInRefused => "Sign-in refused",
        AuditAction.SignOut => "Signed out",
        AuditAction.WrongPassword => "Wrong password",
        AuditAction.Lockout => "Locked out",
        _ => "Removed old sign-in activity",
    };

    /// <summary>A user name nobody has, as both logs show it: "js•••• (6 characters)".</summary>
    public static string Typed(string kept, int length) => $"{Vitals.Api.Auth.SignInLog.Masked(kept, length)} ({length} {(length == 1 ? "character" : "characters")})";
}
