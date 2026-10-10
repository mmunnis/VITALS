using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Settings;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Settings;

public sealed class SettingsServiceTests : IDisposable
{
    private readonly TestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Defaults_apply_when_nothing_is_stored()
    {
        await using var db = _database.CreateContext();

        var settings = await new SettingsService(db, TestServices.ReviewSchedule(db)).GetAsync();

        Assert.Equal(365, settings.Values.DefaultReviewCycleDays);
        Assert.Equal([90, 30, 7], settings.Values.ExpiryReminderWindows);
        Assert.Equal(365, await new SettingsService(db, TestServices.ReviewSchedule(db)).GetDefaultReviewCycleDaysAsync());
    }

    [Fact]
    public async Task Updates_are_stored_as_json_and_read_back()
    {
        await using (var db = _database.CreateContext())
        {
            var result = await new SettingsService(db, TestServices.ReviewSchedule(db)).UpdateAsync(new AppSettingsValues(180, [60, 14, 1]), 0);
            Assert.True(result.IsOk);
        }

        await using var read = _database.CreateContext();
        var rows = await read.AppSettings.OrderBy(s => s.Key).ToListAsync();
        Assert.Equal(["DefaultReviewCycleDays", "ExpiryReminderWindows"], rows.Select(r => r.Key));
        Assert.Equal(["180", "[60,14,1]"], rows.Select(r => r.Value));
        var settings = await new SettingsService(read, TestServices.ReviewSchedule(read)).GetAsync();
        Assert.Equal(180, settings.Values.DefaultReviewCycleDays);
        Assert.Equal([60, 14, 1], settings.Values.ExpiryReminderWindows);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3651)]
    public async Task The_default_review_cycle_is_1_to_3650_days(int days)
    {
        await using var db = _database.CreateContext();

        var result = await new SettingsService(db, TestServices.ReviewSchedule(db)).UpdateAsync(new AppSettingsValues(days, [90, 30, 7]), 0);

        Assert.Equal(new FieldError("defaultReviewCycleDays", "Use a number of days from 1 to 3650."), Assert.Single(result.Errors));
        Assert.Empty(await db.AppSettings.ToListAsync());
    }

    [Fact]
    public async Task Sign_in_activity_is_kept_365_days_until_a_save_changes_it()
    {
        await using (var db = _database.CreateContext())
        {
            var service = new SettingsService(db, TestServices.ReviewSchedule(db));
            Assert.Equal(365, (await service.GetAsync()).Values.SignInRetentionDays);
            Assert.True((await service.UpdateAsync(new AppSettingsValues(365, [90, 30, 7]), 0)).IsOk);
            Assert.False(await db.AppSettings.AnyAsync(s => s.Key == SettingsService.SignInRetentionDaysKey));
            Assert.True((await service.UpdateAsync(new AppSettingsValues(365, [90, 30, 7], SignInRetentionDays: 90), 1)).IsOk);
        }

        await using var read = _database.CreateContext();
        Assert.Equal("90", (await read.AppSettings.SingleAsync(s => s.Key == SettingsService.SignInRetentionDaysKey)).Value);
        Assert.Equal(90, await SettingsService.SignInRetentionDaysAsync(read));
    }

    [Theory]
    [InlineData(29)]
    [InlineData(3651)]
    public async Task Sign_in_activity_is_kept_30_to_3650_days(int days)
    {
        await using var db = _database.CreateContext();

        var result = await new SettingsService(db, TestServices.ReviewSchedule(db)).UpdateAsync(new AppSettingsValues(365, [90, 30, 7], SignInRetentionDays: days), 0);

        Assert.Equal(new FieldError("signInRetentionDays", "Use a whole number of days from 30 to 3,650."), Assert.Single(result.Errors));
    }

    public static TheoryData<int[], string, string> BadWindows() => new()
    {
        { [], "expiryReminderWindows", "Add at least one reminder window." },
        { [90, 0], "expiryReminderWindows[1]", "Use a number of days from 1 to 365." },
        { [366, 30], "expiryReminderWindows[0]", "Use a number of days from 1 to 365." },
        { [30, 30], "expiryReminderWindows[1]", "This window is already in the list." },
        { [7, 30, 90], "expiryReminderWindows", "List the windows from longest to shortest, for example 90, 30, 7." },
    };

    [Theory]
    [MemberData(nameof(BadWindows))]
    public async Task Reminder_windows_are_distinct_descending_and_1_to_365_days(int[] windows, string path, string message)
    {
        await using var db = _database.CreateContext();

        var result = await new SettingsService(db, TestServices.ReviewSchedule(db)).UpdateAsync(new AppSettingsValues(365, windows), 0);

        Assert.Equal(new FieldError(path, message), Assert.Single(result.Errors));
    }

    [Fact]
    public async Task Unreadable_or_invalid_stored_values_fall_back_to_the_defaults()
    {
        await using var db = _database.CreateContext();
        db.AppSettings.AddRange(
            new AppSettingEntity { Key = SettingsService.DefaultReviewCycleDaysKey, Value = "\"often\"" },
            new AppSettingEntity { Key = SettingsService.ExpiryReminderWindowsKey, Value = "[5,5]" });
        await db.SaveChangesAsync();

        var settings = await new SettingsService(db, TestServices.ReviewSchedule(db)).GetAsync();

        Assert.Equal(SettingsService.Defaults.DefaultReviewCycleDays, settings.Values.DefaultReviewCycleDays);
        Assert.Equal(SettingsService.Defaults.ExpiryReminderWindows, settings.Values.ExpiryReminderWindows);
    }

    [Fact]
    public async Task Internal_seed_keys_are_never_read_or_written()
    {
        await using (var db = _database.CreateContext())
        {
            db.AppSettings.Add(new AppSettingEntity { Key = "Seed:ReferenceDataVersion", Value = "3" });
            await db.SaveChangesAsync();
            Assert.True((await new SettingsService(db, TestServices.ReviewSchedule(db)).UpdateAsync(new AppSettingsValues(200, [30]), 0)).IsOk);
        }

        await using var read = _database.CreateContext();
        Assert.Equal("3", (await read.AppSettings.SingleAsync(s => s.Key == "Seed:ReferenceDataVersion")).Value);
        Assert.True(SettingsService.IsInternalKey("Seed:ReferenceDataVersion"));
        Assert.True(SettingsService.IsInternalKey("seed:anything"));
        Assert.False(SettingsService.IsInternalKey(SettingsService.DefaultReviewCycleDaysKey));
    }

    [Fact]
    public async Task Updating_again_overwrites_the_existing_rows()
    {
        await using (var db = _database.CreateContext())
        {
            Assert.True((await new SettingsService(db, TestServices.ReviewSchedule(db)).UpdateAsync(new AppSettingsValues(180, [60, 14, 1]), 0)).IsOk);
        }

        await using (var db = _database.CreateContext())
        {
            Assert.True((await new SettingsService(db, TestServices.ReviewSchedule(db)).UpdateAsync(new AppSettingsValues(90, [30, 5]), 1)).IsOk);
        }

        await using var read = _database.CreateContext();
        var rows = await read.AppSettings.OrderBy(s => s.Key).ToListAsync();
        Assert.Equal(["90", "[30,5]"], rows.Select(r => r.Value));
        var settings = await new SettingsService(read, TestServices.ReviewSchedule(read)).GetAsync();
        Assert.Equal(90, settings.Values.DefaultReviewCycleDays);
        Assert.Equal([30, 5], settings.Values.ExpiryReminderWindows);
    }

    [Fact]
    public async Task The_first_save_losing_a_race_is_a_conflict()
    {
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = _database.CreateContext();
            Assert.True((await new SettingsService(other, TestServices.ReviewSchedule(other)).UpdateAsync(new AppSettingsValues(180, [60, 14, 1]), 0)).IsOk);
        });

        await using (var db = _database.CreateContext(rival))
        {
            var result = await new SettingsService(db, TestServices.ReviewSchedule(db)).UpdateAsync(new AppSettingsValues(90, [30, 5]), 0);

            Assert.Equal(OperationStatus.Conflict, result.Status);
            Assert.Equal("Someone else changed the settings. Reload them and try again.", result.Message);
            Assert.Equal(1, result.CurrentVersion);
        }

        await using var read = _database.CreateContext();
        Assert.Equal(180, (await new SettingsService(read, TestServices.ReviewSchedule(read)).GetAsync()).Values.DefaultReviewCycleDays);
    }

    [Fact]
    public void A_missing_key_is_not_internal()
    {
        Assert.False(SettingsService.IsInternalKey(null));
    }

    [Fact]
    public async Task Settings_start_at_version_0_and_each_update_adds_one()
    {
        await using (var db = _database.CreateContext())
        {
            Assert.Equal(0, (await new SettingsService(db, TestServices.ReviewSchedule(db)).GetAsync()).Version);
            Assert.Equal(1, (await new SettingsService(db, TestServices.ReviewSchedule(db)).UpdateAsync(new AppSettingsValues(180, [60]), 0)).Value!.Version);
            Assert.Equal(2, (await new SettingsService(db, TestServices.ReviewSchedule(db)).UpdateAsync(new AppSettingsValues(90, [30]), 1)).Value!.Version);
        }

        await using var read = _database.CreateContext();
        Assert.Equal(2, (await new SettingsService(read, TestServices.ReviewSchedule(read)).GetAsync()).Version);
        Assert.Equal(2, (await read.Counters.SingleAsync(c => c.Name == "Settings")).Value);

        // The windows changed twice, and the Reminders settings page shows them too.
        Assert.Equal(2, (await read.Counters.SingleAsync(c => c.Name == "Reminders")).Value);
    }

    [Fact]
    public async Task A_stale_expected_version_is_a_conflict_and_nothing_is_saved()
    {
        await using var db = _database.CreateContext();
        Assert.True((await new SettingsService(db, TestServices.ReviewSchedule(db)).UpdateAsync(new AppSettingsValues(180, [60]), 0)).IsOk);

        var result = await new SettingsService(db, TestServices.ReviewSchedule(db)).UpdateAsync(new AppSettingsValues(90, [30]), 0);

        Assert.Equal(OperationStatus.Conflict, result.Status);
        Assert.Equal("Someone else changed the settings. Reload them and try again.", result.Message);
        Assert.Equal(1, result.CurrentVersion);
        Assert.Equal(180, (await new SettingsService(db, TestServices.ReviewSchedule(db)).GetAsync()).Values.DefaultReviewCycleDays);
    }

    [Fact]
    public async Task An_update_that_loses_a_race_when_a_version_is_stored_is_a_conflict()
    {
        await using (var db = _database.CreateContext())
        {
            Assert.True((await new SettingsService(db, TestServices.ReviewSchedule(db)).UpdateAsync(new AppSettingsValues(180, [60]), 0)).IsOk);
        }

        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = _database.CreateContext();
            Assert.True((await new SettingsService(other, TestServices.ReviewSchedule(other)).UpdateAsync(new AppSettingsValues(120, [45]), 1)).IsOk);
        });

        await using (var db = _database.CreateContext(rival))
        {
            var result = await new SettingsService(db, TestServices.ReviewSchedule(db)).UpdateAsync(new AppSettingsValues(90, [30]), 1);

            Assert.Equal(OperationStatus.Conflict, result.Status);
            Assert.Equal(2, result.CurrentVersion);
        }

        await using var read = _database.CreateContext();
        var stored = await new SettingsService(read, TestServices.ReviewSchedule(read)).GetAsync();
        Assert.Equal((2, 120), (stored.Version, stored.Values.DefaultReviewCycleDays));
    }

    [Fact]
    public async Task Changing_the_default_cycle_recomputes_the_review_dates_of_records_without_a_class_cycle()
    {
        SystemRecord system;
        await using (var db = _database.CreateContext())
        {
            system = await TestData.AddSystemAsync(db); // class A, but no SystemClass lookups exist here, so the default applies
        }

        await using (var db = _database.CreateContext())
        {
            Assert.True((await new SettingsService(db, TestServices.ReviewSchedule(db)).UpdateAsync(new AppSettingsValues(180, [30]), 0)).IsOk);
        }

        await using var read = _database.CreateContext();
        var stored = await read.Records.SingleAsync(r => r.Id == system.Id);
        Assert.Equal((DateOnly.FromDateTime(TestData.Now).AddDays(180), system.ConcurrencyStamp), (stored.NextReviewDue, stored.ConcurrencyStamp));
    }

    [Fact]
    public async Task Saving_the_same_default_cycle_leaves_the_review_dates_alone()
    {
        Guid systemId;
        await using (var db = _database.CreateContext())
        {
            var system = await TestData.AddSystemAsync(db);
            system.NextReviewDue = new DateOnly(2030, 1, 1); // a recompute would change this
            await db.SaveChangesAsync();
            systemId = system.Id;
        }

        await using (var db = _database.CreateContext())
        {
            Assert.True((await new SettingsService(db, TestServices.ReviewSchedule(db)).UpdateAsync(new AppSettingsValues(365, [60, 30]), 0)).IsOk);
        }

        await using var read = _database.CreateContext();
        Assert.Equal(new DateOnly(2030, 1, 1), (await read.Records.SingleAsync(r => r.Id == systemId)).NextReviewDue);
    }

    [Fact]
    public async Task A_database_error_that_is_not_a_rival_change_is_not_reported_as_a_conflict()
    {
        await using var db = _database.CreateContext(new ThrowOnSave());

        await Assert.ThrowsAsync<DbUpdateException>(() => new SettingsService(db, TestServices.ReviewSchedule(db)).UpdateAsync(new AppSettingsValues(90, [30]), 0));
    }

    [Fact]
    public async Task A_cancellation_after_the_save_does_not_stop_the_recompute()
    {
        SystemRecord system;
        await using (var db = _database.CreateContext())
        {
            system = await TestData.AddSystemAsync(db);
        }

        using var cancel = new CancellationTokenSource();
        await using (var db = _database.CreateContext(new CancelAfterSave(cancel)))
        {
            // The caller's token is cancelled once the settings are stored; the later read may throw, but the recompute must not be skipped.
            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => new SettingsService(db, TestServices.ReviewSchedule(db)).UpdateAsync(new AppSettingsValues(180, [30]), 0, cancel.Token));
        }

        await using var read = _database.CreateContext();
        Assert.Equal(DateOnly.FromDateTime(TestData.Now).AddDays(180), (await read.Records.SingleAsync(r => r.Id == system.Id)).NextReviewDue);
    }
}
