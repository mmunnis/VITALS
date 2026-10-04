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

        var settings = await new SettingsService(db).GetAsync();

        Assert.Equal(365, settings.DefaultReviewCycleDays);
        Assert.Equal([90, 30, 7], settings.ExpiryReminderWindows);
        Assert.Equal(365, await new SettingsService(db).GetDefaultReviewCycleDaysAsync());
    }

    [Fact]
    public async Task Updates_are_stored_as_json_and_read_back()
    {
        await using (var db = _database.CreateContext())
        {
            var result = await new SettingsService(db).UpdateAsync(new AppSettingsValues(180, [60, 14, 1]));
            Assert.True(result.IsOk);
        }

        await using var read = _database.CreateContext();
        var rows = await read.AppSettings.OrderBy(s => s.Key).ToListAsync();
        Assert.Equal(["DefaultReviewCycleDays", "ExpiryReminderWindows"], rows.Select(r => r.Key));
        Assert.Equal(["180", "[60,14,1]"], rows.Select(r => r.Value));
        var settings = await new SettingsService(read).GetAsync();
        Assert.Equal(180, settings.DefaultReviewCycleDays);
        Assert.Equal([60, 14, 1], settings.ExpiryReminderWindows);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3651)]
    public async Task The_default_review_cycle_is_1_to_3650_days(int days)
    {
        await using var db = _database.CreateContext();

        var result = await new SettingsService(db).UpdateAsync(new AppSettingsValues(days, [90, 30, 7]));

        Assert.Equal(new FieldError("defaultReviewCycleDays", "Use a number of days from 1 to 3650."), Assert.Single(result.Errors));
        Assert.Empty(await db.AppSettings.ToListAsync());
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

        var result = await new SettingsService(db).UpdateAsync(new AppSettingsValues(365, windows));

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

        var settings = await new SettingsService(db).GetAsync();

        Assert.Equal(SettingsService.Defaults.DefaultReviewCycleDays, settings.DefaultReviewCycleDays);
        Assert.Equal(SettingsService.Defaults.ExpiryReminderWindows, settings.ExpiryReminderWindows);
    }

    [Fact]
    public async Task Internal_seed_keys_are_never_read_or_written()
    {
        await using (var db = _database.CreateContext())
        {
            db.AppSettings.Add(new AppSettingEntity { Key = "Seed:ReferenceDataVersion", Value = "3" });
            await db.SaveChangesAsync();
            Assert.True((await new SettingsService(db).UpdateAsync(new AppSettingsValues(200, [30]))).IsOk);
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
            Assert.True((await new SettingsService(db).UpdateAsync(new AppSettingsValues(180, [60, 14, 1]))).IsOk);
        }

        await using (var db = _database.CreateContext())
        {
            Assert.True((await new SettingsService(db).UpdateAsync(new AppSettingsValues(90, [30, 5]))).IsOk);
        }

        await using var read = _database.CreateContext();
        var rows = await read.AppSettings.OrderBy(s => s.Key).ToListAsync();
        Assert.Equal(["90", "[30,5]"], rows.Select(r => r.Value));
        var settings = await new SettingsService(read).GetAsync();
        Assert.Equal(90, settings.DefaultReviewCycleDays);
        Assert.Equal([30, 5], settings.ExpiryReminderWindows);
    }

    [Fact]
    public async Task The_first_save_losing_a_race_is_a_conflict()
    {
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = _database.CreateContext();
            Assert.True((await new SettingsService(other).UpdateAsync(new AppSettingsValues(180, [60, 14, 1]))).IsOk);
        });

        await using (var db = _database.CreateContext(rival))
        {
            var result = await new SettingsService(db).UpdateAsync(new AppSettingsValues(90, [30, 5]));

            Assert.Equal(OperationStatus.Conflict, result.Status);
            Assert.Equal("Someone else changed the settings. Reload them and try again.", result.Message);
        }

        await using var read = _database.CreateContext();
        Assert.Equal(180, (await new SettingsService(read).GetAsync()).DefaultReviewCycleDays);
    }

    [Fact]
    public void A_missing_key_is_not_internal()
    {
        Assert.False(SettingsService.IsInternalKey(null));
    }
}
