using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Lookups;
using Vitals.Data.Reviews;

namespace Vitals.Data.Settings;

/// <summary>The app-wide settings administrators edit (spec 4.5). SMTP and schedule settings join later.</summary>
public sealed record AppSettingsValues(int DefaultReviewCycleDays, IReadOnlyList<int> ExpiryReminderWindows);

/// <summary>The settings with their version. Send the version back when updating.</summary>
public sealed record SettingsSnapshot(AppSettingsValues Values, long Version);

/// <summary>
/// Typed access to the AppSettings table. Only the keys below are read or written, so internal keys
/// (those starting with "Seed:", used by seeding in Phase 5) are never returned or writable.
/// A stored value that cannot be read, or breaks the rules, falls back to its default.
/// </summary>
public sealed class SettingsService(VitalsDbContext db, ReviewScheduleService reviewSchedule)
{
    public const string DefaultReviewCycleDaysKey = "DefaultReviewCycleDays";
    public const string ExpiryReminderWindowsKey = "ExpiryReminderWindows";
    public const string InternalKeyPrefix = "Seed:";
    public const int MinReminderWindowDays = 1;
    public const int MaxReminderWindowDays = 365;

    private const string ChangedMessage = "Someone else changed the settings. Reload them and try again.";

    public static AppSettingsValues Defaults { get; } = new(365, [90, 30, 7]);

    public static bool IsInternalKey(string? key) => key is not null && key.StartsWith(InternalKeyPrefix, StringComparison.OrdinalIgnoreCase);

    public async Task<SettingsSnapshot> GetAsync(CancellationToken cancellationToken = default)
    {
        // The version is read first: if a save lands in between, the next update is refused instead of overwriting it.
        var version = await Versions.ReadAsync(db, Versions.Settings, cancellationToken);
        return new SettingsSnapshot(await ReadValuesAsync(db, cancellationToken), version);
    }

    /// <summary>
    /// The stored settings, each falling back to its default when missing or unreadable. Static so the review recompute,
    /// which this service calls when the default cycle changes, can read them without a dependency cycle.
    /// </summary>
    internal static async Task<AppSettingsValues> ReadValuesAsync(VitalsDbContext db, CancellationToken cancellationToken)
    {
        var stored = await db.AppSettings
            .AsNoTracking()
            .Where(s => s.Key == DefaultReviewCycleDaysKey || s.Key == ExpiryReminderWindowsKey)
            .ToDictionaryAsync(s => s.Key, s => s.Value, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var days = TryRead<int>(stored, DefaultReviewCycleDaysKey, out var storedDays) && CycleErrors(storedDays).Count == 0
            ? storedDays
            : Defaults.DefaultReviewCycleDays;
        var windows = TryRead<int[]>(stored, ExpiryReminderWindowsKey, out var storedWindows) && WindowErrors(storedWindows).Count == 0
            ? storedWindows
            : Defaults.ExpiryReminderWindows;
        return new AppSettingsValues(days, windows);
    }

    public async Task<int> GetDefaultReviewCycleDaysAsync(CancellationToken cancellationToken = default) =>
        (await GetAsync(cancellationToken)).Values.DefaultReviewCycleDays;

    /// <summary>
    /// Validates and stores every setting. <paramref name="expectedVersion"/> is the <see cref="SettingsSnapshot.Version"/>
    /// the administrator edited; if the settings changed since, the result is Conflict and nothing is written. When the
    /// default review cycle changes, every record's NextReviewDue is recomputed right after the save
    /// (<see cref="ReviewScheduleService.RecomputeAllAsync"/>).
    /// </summary>
    public async Task<OperationResult<SettingsSnapshot>> UpdateAsync(AppSettingsValues values, long expectedVersion, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);
        var errors = CycleErrors(values.DefaultReviewCycleDays).Concat(WindowErrors(values.ExpiryReminderWindows)).ToList();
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

    private async Task UpsertAsync(string key, string json, CancellationToken cancellationToken)
    {
        var row = await db.AppSettings.FindAsync([key], cancellationToken);
        if (row is null)
        {
            db.AppSettings.Add(new AppSettingEntity { Key = key, Value = json });
        }
        else
        {
            row.Value = json;
        }
    }
}
