using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Vitals.Core.Export;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Lookups;
using Vitals.Data.Reminders;
using Vitals.Data.Reviews;

namespace Vitals.Data.Settings;

/// <summary>
/// The app-wide settings administrators edit (spec 4.5; the admin screens spec, 3.4): the default review cycle, the
/// reminder windows, the organization's name (shown on the sign-in page, the dashboard and every record's plate, and the
/// export theme's default), the public address (the bare origin every link in an email starts with) and how many days
/// sign-in activity is kept in the audit log (the audit history spec, 3.4). A name or an address left out is null:
/// saving null clears it.
/// </summary>
public sealed record AppSettingsValues(
    int DefaultReviewCycleDays,
    IReadOnlyList<int> ExpiryReminderWindows,
    string? OrganizationName = null,
    string? PublicAddress = null,
    int SignInRetentionDays = SettingsService.DefaultSignInRetentionDays);

/// <summary>
/// The settings with their version. Send the version back when updating. <see cref="PublicAddressConfigured"/> says the
/// server's configuration sets the public address, so a save leaves it as it is.
/// </summary>
public sealed record SettingsSnapshot(AppSettingsValues Values, long Version, bool PublicAddressConfigured = false);

/// <summary>
/// Typed access to the AppSettings table. Only the keys below are read or written, so internal keys
/// (those starting with "Seed:", used by seeding in Phase 5) are never returned or writable.
/// A stored value that cannot be read, or breaks the rules, falls back to its default.
/// </summary>
public sealed class SettingsService(VitalsDbContext db, ReviewScheduleService reviewSchedule, IConfiguration? configuration = null)
{
    public const string DefaultReviewCycleDaysKey = "DefaultReviewCycleDays";
    public const string ExpiryReminderWindowsKey = "ExpiryReminderWindows";
    public const string OrganizationNameKey = "OrganizationName";
    public const string PublicAddressKey = "PublicAddress";
    public const string SignInRetentionDaysKey = "SignInRetentionDays";
    public const string InternalKeyPrefix = "Seed:";
    public const int MinReminderWindowDays = 1;
    public const int MaxReminderWindowDays = 365;
    public const int MaxAddressLength = 500;

    /// <summary>"Keep sign-in activity for": 30 to 3,650 days, 365 unless changed (the audit history spec, 3.4).</summary>
    public const int MinSignInRetentionDays = 30;
    public const int MaxSignInRetentionDays = 3650;
    public const int DefaultSignInRetentionDays = 365;

    /// <summary>The configuration key that sets the public address, which then can't be changed on the Settings page.</summary>
    public const string PublicAddressConfigurationKey = "PublicAddress";

    /// <summary>The key that set it when it was a reminders setting (sub-project 5b), still read when <see cref="PublicAddressConfigurationKey"/> isn't set.</summary>
    public const string OldPublicAddressConfigurationKey = "Reminders:PublicBaseUrl";

    public const string NotAnAddressMessage = "Start with https:// so the address works as a link, for example https://vitals.riverton.example.";
    public const string AddressWithPathMessage = "Use the address alone, without a path or anything after it, for example https://vitals.riverton.example: VITALS answers at the root of its address.";
    public const string AddressNeededMessage = "Reminders are on, so the public address can’t be empty: every link in a reminder starts with it.";

    private const string ChangedMessage = "Someone else changed the settings. Reload them and try again.";

    public static AppSettingsValues Defaults { get; } = new(365, [90, 30, 7]);

    public static bool IsInternalKey(string? key) => key is not null && key.StartsWith(InternalKeyPrefix, StringComparison.OrdinalIgnoreCase);

    public async Task<SettingsSnapshot> GetAsync(CancellationToken cancellationToken = default)
    {
        // The version is read first: if a save lands in between, the next update is refused instead of overwriting it.
        var version = await Versions.ReadAsync(db, Versions.Settings, cancellationToken);
        var values = await ReadValuesAsync(db, cancellationToken);
        var (address, configured) = await PublicAddressAsync(db, configuration, cancellationToken);
        return new SettingsSnapshot(values with { PublicAddress = address }, version, configured);
    }

    /// <summary>The organization's name, or null: anyone may read it, the sign-in page included.</summary>
    public static async Task<string?> OrganizationNameAsync(VitalsDbContext db, CancellationToken cancellationToken = default) =>
        (await ReadValuesAsync(db, cancellationToken)).OrganizationName;

    /// <summary>
    /// The public address in force: the configured one (<see cref="PublicAddressConfigurationKey"/>, or else
    /// <see cref="OldPublicAddressConfigurationKey"/>) when it is a valid address, otherwise the stored one.
    /// </summary>
    public static async Task<(string? Address, bool Configured)> PublicAddressAsync(VitalsDbContext db, IConfiguration? configuration, CancellationToken cancellationToken = default)
    {
        var text = configuration?[PublicAddressConfigurationKey] is { Length: > 0 } key ? key : configuration?[OldPublicAddressConfigurationKey];
        if (!string.IsNullOrWhiteSpace(text) && Address(text, out var error) is { } configured && error is null)
        {
            return (configured, true);
        }

        return ((await ReadValuesAsync(db, cancellationToken)).PublicAddress, false);
    }

    /// <summary>
    /// The stored settings, each falling back to its default when missing or unreadable. Static so the review recompute,
    /// which this service calls when the default cycle changes, can read them without a dependency cycle.
    /// </summary>
    internal static async Task<AppSettingsValues> ReadValuesAsync(VitalsDbContext db, CancellationToken cancellationToken)
    {
        var stored = await db.AppSettings
            .AsNoTracking()
            .Where(s => s.Key == DefaultReviewCycleDaysKey || s.Key == ExpiryReminderWindowsKey || s.Key == OrganizationNameKey || s.Key == PublicAddressKey || s.Key == SignInRetentionDaysKey)
            .ToDictionaryAsync(s => s.Key, s => s.Value, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var days = TryRead<int>(stored, DefaultReviewCycleDaysKey, out var storedDays) && CycleErrors(storedDays).Count == 0
            ? storedDays
            : Defaults.DefaultReviewCycleDays;
        var windows = TryRead<int[]>(stored, ExpiryReminderWindowsKey, out var storedWindows) && WindowErrors(storedWindows).Count == 0
            ? storedWindows
            : Defaults.ExpiryReminderWindows;
        var name = TryRead<string>(stored, OrganizationNameKey, out var storedName) && NameErrors(storedName).Count == 0 ? storedName.Trim() : null;
        var address = TryRead<string>(stored, PublicAddressKey, out var storedAddress) && Address(storedAddress, out var addressError) is { } valid && addressError is null ? valid : null;
        var kept = TryRead<int>(stored, SignInRetentionDaysKey, out var storedKept) && RetentionErrors(storedKept).Count == 0 ? storedKept : DefaultSignInRetentionDays;
        return new AppSettingsValues(days, windows, string.IsNullOrEmpty(name) ? null : name, address, kept);
    }

    public async Task<int> GetDefaultReviewCycleDaysAsync(CancellationToken cancellationToken = default) =>
        (await GetAsync(cancellationToken)).Values.DefaultReviewCycleDays;

    /// <summary>How many days sign-in activity is kept: the daily clean-up removes what is older.</summary>
    public static async Task<int> SignInRetentionDaysAsync(VitalsDbContext db, CancellationToken cancellationToken = default) =>
        (await ReadValuesAsync(db, cancellationToken)).SignInRetentionDays;

    /// <summary>
    /// Validates and stores every setting. <paramref name="expectedVersion"/> is the <see cref="SettingsSnapshot.Version"/>
    /// the administrator edited; if the settings changed since, the result is Conflict and nothing is written. When the
    /// default review cycle changes, every record's NextReviewDue is recomputed right after the save
    /// (<see cref="ReviewScheduleService.RecomputeAllAsync"/>).
    /// </summary>
    public async Task<OperationResult<SettingsSnapshot>> UpdateAsync(AppSettingsValues values, long expectedVersion, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);
        var errors = CycleErrors(values.DefaultReviewCycleDays).Concat(WindowErrors(values.ExpiryReminderWindows)).Concat(RetentionErrors(values.SignInRetentionDays)).ToList();
        var name = values.OrganizationName?.Trim();
        errors.AddRange(NameErrors(name));
        var (_, configured) = await PublicAddressAsync(db, configuration, cancellationToken);
        var address = Address(values.PublicAddress, out var addressError);
        if (!configured && addressError is not null)
        {
            errors.Add(new FieldError("publicAddress", addressError));
        }
        else if (!configured && address is null && await ReminderSettingsService.EnabledAsync(db, configuration, cancellationToken))
        {
            errors.Add(new FieldError("publicAddress", AddressNeededMessage));
        }

        if (errors.Count > 0)
        {
            return OperationResult<SettingsSnapshot>.Invalid(errors);
        }

        if (await Versions.CheckAsync(db, Versions.Settings, expectedVersion, cancellationToken) is not { } counter)
        {
            return OperationResult<SettingsSnapshot>.Conflict(ChangedMessage, await Versions.ReadAsync(db, Versions.Settings, cancellationToken));
        }

        var before = await ReadValuesAsync(db, cancellationToken);
        await UpsertAsync(DefaultReviewCycleDaysKey, JsonSerializer.Serialize(values.DefaultReviewCycleDays), cancellationToken);
        await UpsertAsync(ExpiryReminderWindowsKey, JsonSerializer.Serialize(values.ExpiryReminderWindows), cancellationToken);
        await UpsertAsync(OrganizationNameKey, string.IsNullOrEmpty(name) ? null : JsonSerializer.Serialize(name), cancellationToken);
        if (values.SignInRetentionDays != before.SignInRetentionDays)
        {
            // Stored only once it is changed, so a save that keeps 365 doesn't record it as a change.
            await UpsertAsync(SignInRetentionDaysKey, JsonSerializer.Serialize(values.SignInRetentionDays), cancellationToken);
        }
        if (!configured)
        {
            await UpsertAsync(PublicAddressKey, address is null ? null : JsonSerializer.Serialize(address), cancellationToken);
        }

        Versions.Bump(db, counter);
        if (!before.ExpiryReminderWindows.SequenceEqual(values.ExpiryReminderWindows))
        {
            // The Reminders settings page shows the windows too: a save from a copy read before this one is refused.
            Versions.Bump(db, await db.Counters.SingleOrDefaultAsync(c => c.Name == Versions.Reminders, cancellationToken) ?? new CounterEntity { Name = Versions.Reminders, Value = 0 });
        }
        if (!await Versions.SaveAsync(db, Versions.Settings, expectedVersion, cancellationToken))
        {
            return OperationResult<SettingsSnapshot>.Conflict(ChangedMessage, await Versions.ReadAsync(db, Versions.Settings, cancellationToken));
        }

        if (before.DefaultReviewCycleDays != values.DefaultReviewCycleDays)
        {
            // After the save, not in it: a collision with an editor's record save must not undo the administrator's change.
            // The recompute logs any system it could not update and never throws; it ignores the caller's token,
            // because the change it follows is already stored and must not be left half applied.
            await reviewSchedule.RecomputeAllAsync("the default review cycle changed", CancellationToken.None);
        }

        return OperationResult<SettingsSnapshot>.Ok(await GetAsync(cancellationToken));
    }

    /// <summary>
    /// Moves a public address saved with the reminder settings (sub-project 5b) to the general settings, once, at
    /// startup: the reminder settings lose it, and the general settings get its origin unless they have an address
    /// already. VITALS answers at the root of its address, so a path is dropped (and logged). True when something moved.
    /// </summary>
    public static async Task<bool> MovePublicAddressAsync(VitalsDbContext db, ILogger logger, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(logger);
        var row = await db.AppSettings.SingleOrDefaultAsync(s => s.Key == ReminderSettingsService.SettingsKey, cancellationToken);
        JsonObject? stored;
        try
        {
            stored = row is null ? null : JsonNode.Parse(row.Value) as JsonObject;
        }
        catch (JsonException)
        {
            stored = null;
        }

        if (row is null || stored is null || !stored.ContainsKey("publicBaseUrl"))
        {
            return false;
        }

        var old = stored["publicBaseUrl"] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
        stored.Remove("publicBaseUrl");
        row.Value = stored.ToJsonString();
        var origin = Address(old, out var error);
        if (error == AddressWithPathMessage && Uri.TryCreate(old!.Trim(), UriKind.Absolute, out var uri) && uri.UserInfo.Length == 0)
        {
            // Only the host is logged: what came after it (a path, a query) might hold something that isn't for a log.
            origin = uri.GetLeftPart(UriPartial.Authority);
            logger.LogWarning("The reminders' public address moved to Settings as {Origin}: VITALS answers at the root of its address, so what came after the host was dropped.", origin);
        }
        else if (error is not null)
        {
            origin = null;
            logger.LogWarning("The reminders' public address wasn't a usable address, so it didn't move to Settings. Set the public address on the Settings page.");
        }

        if (origin is not null && !await db.AppSettings.AnyAsync(s => s.Key == PublicAddressKey, cancellationToken))
        {
            db.AppSettings.Add(new AppSettingEntity { Key = PublicAddressKey, Value = JsonSerializer.Serialize(origin) });
        }

        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>
    /// The public address as stored: an absolute http or https address with nothing after its host and port, without a
    /// trailing slash, or null when <paramref name="text"/> is empty. <paramref name="error"/> says what is wrong.
    /// </summary>
    public static string? Address(string? text, out string? error)
    {
        error = null;
        var trimmed = text?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > MaxAddressLength || trimmed.Any(char.IsControl) || trimmed.Contains(' ', StringComparison.Ordinal)
            || !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || !trimmed.Contains("://", StringComparison.Ordinal))
        {
            error = NotAnAddressMessage;
            return null;
        }

        if (uri.UserInfo.Length > 0 || uri.AbsolutePath != "/" || uri.Query.Length > 0 || uri.Fragment.Length > 0 || trimmed.EndsWith('?') || trimmed.EndsWith('#'))
        {
            error = AddressWithPathMessage;
            return null;
        }

        return uri.GetLeftPart(UriPartial.Authority);
    }

    private static List<FieldError> NameErrors(string? name) =>
        name is { Length: > 0 } && (name.Length > ThemeRules.MaxOrganizationLength || !ThemeRules.IsOneLine(name))
            ? [new FieldError("organizationName", $"Use one line of at most {ThemeRules.MaxOrganizationLength} characters.")]
            : [];

    private static List<FieldError> RetentionErrors(int days) =>
        days is < MinSignInRetentionDays or > MaxSignInRetentionDays
            ? [new FieldError("signInRetentionDays", "Use a whole number of days from 30 to 3,650.")]
            : [];

    private static List<FieldError> CycleErrors(int days) =>
        days is < LookupService.MinReviewCycleDays or > LookupService.MaxReviewCycleDays
            ? [new FieldError("defaultReviewCycleDays", $"Use a number of days from {LookupService.MinReviewCycleDays} to {LookupService.MaxReviewCycleDays}.")]
            : [];

    /// <summary>The reminder windows' problems, keyed under <paramref name="name"/> (the Reminders settings page says <c>windows</c>).</summary>
    internal static List<FieldError> WindowErrors(IReadOnlyList<int>? windows, string name = "expiryReminderWindows")
    {
        var path = FieldPath.Root(name);
        if (windows is null || windows.Count == 0)
        {
            return [new FieldError(path, "Add at least one reminder window.")];
        }

        var errors = new List<FieldError>();
        var seen = new HashSet<int>();
        for (var i = 0; i < windows.Count; i++)
        {
            if (windows[i] is < MinReminderWindowDays or > MaxReminderWindowDays)
            {
                errors.Add(new FieldError(path.Index(i), $"Use a number of days from {MinReminderWindowDays} to {MaxReminderWindowDays}."));
            }
            else if (!seen.Add(windows[i]))
            {
                errors.Add(new FieldError(path.Index(i), "This window is already in the list."));
            }
        }

        if (errors.Count == 0 && !windows.SequenceEqual(windows.OrderDescending()))
        {
            errors.Add(new FieldError(path, "List the windows from longest to shortest, for example 90, 30, 7."));
        }

        return errors;
    }

    private static bool TryRead<T>(IReadOnlyDictionary<string, string> stored, string key, out T value)
    {
        value = default!;
        if (!stored.TryGetValue(key, out var json))
        {
            return false;
        }

        try
        {
            if (JsonSerializer.Deserialize<T>(json) is not { } parsed)
            {
                return false;
            }

            value = parsed;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>Writes a setting's row, or deletes it when <paramref name="json"/> is null.</summary>
    private async Task UpsertAsync(string key, string? json, CancellationToken cancellationToken)
    {
        var row = await db.AppSettings.FindAsync([key], cancellationToken);
        if (json is null)
        {
            if (row is not null)
            {
                db.AppSettings.Remove(row);
            }
        }
        else if (row is null)
        {
            db.AppSettings.Add(new AppSettingEntity { Key = key, Value = json });
        }
        else
        {
            row.Value = json;
        }
    }
}
