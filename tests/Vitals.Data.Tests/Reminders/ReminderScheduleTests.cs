using Vitals.Data.Reminders;

namespace Vitals.Data.Tests.Reminders;

/// <summary>When the daily run is due (sub-project 5 spec 3 "5b"): today's run time in the server's own time zone.</summary>
public sealed class ReminderScheduleTests
{
    private static readonly TimeOnly Seven = new(7, 0);
    private static readonly TimeZoneInfo Central = TimeZoneInfo.CreateCustomTimeZone("Central", TimeSpan.FromHours(-5), "Central", "Central");
    private static readonly TimeZoneInfo Sydney = TimeZoneInfo.CreateCustomTimeZone("Sydney", TimeSpan.FromHours(10), "Sydney", "Sydney");

    private static DateTimeOffset Utc(int day, int hour, int minute = 0) => new(2026, 10, day, hour, minute, 0, TimeSpan.Zero);

    [Fact]
    public void A_run_is_due_once_today_s_run_time_has_passed_in_the_server_s_time_zone()
    {
        Assert.Null(ReminderSchedule.Passed(Utc(3, 11, 59), Central, Seven));
        Assert.Equal(Utc(3, 12), ReminderSchedule.Passed(Utc(3, 12), Central, Seven));
        Assert.Equal(Utc(3, 12), ReminderSchedule.Passed(Utc(4, 4, 59), Central, Seven));
        Assert.Null(ReminderSchedule.Passed(Utc(4, 5), Central, Seven));
    }

    [Fact]
    public void A_run_is_named_by_the_utc_day_of_its_scheduled_time_so_servers_in_any_zone_agree()
    {
        var central = ReminderSchedule.Passed(Utc(3, 13), Central, Seven)!.Value;
        var sydney = ReminderSchedule.Passed(Utc(3, 13), Sydney, Seven)!.Value;

        Assert.Equal((new DateOnly(2026, 10, 3), new DateOnly(2026, 10, 2)), (ReminderSchedule.DayOf(central), ReminderSchedule.DayOf(sydney)));
        Assert.Equal(Utc(2, 21), sydney);
    }

    [Fact]
    public void The_next_run_is_today_s_until_it_has_passed_then_tomorrow_s()
    {
        Assert.Equal(Utc(3, 12), ReminderSchedule.Next(Utc(3, 9), Central, Seven));
        Assert.Equal(Utc(4, 12), ReminderSchedule.Next(Utc(3, 12), Central, Seven));
    }

    [Fact]
    public void A_run_time_a_clock_change_skips_is_taken_an_hour_later()
    {
        var rule = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
            new DateTime(2026, 1, 1),
            new DateTime(2026, 12, 31),
            TimeSpan.FromHours(1),
            TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 8),
            TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 2, 0, 0), 11, 1));
        var zone = TimeZoneInfo.CreateCustomTimeZone("Changes", TimeSpan.FromHours(-6), "Changes", "Changes", "Changes summer", [rule]);

        Assert.Equal(new DateTimeOffset(2026, 3, 8, 3, 30, 0, TimeSpan.FromHours(-5)), ReminderSchedule.Next(new DateTimeOffset(2026, 3, 8, 0, 0, 0, TimeSpan.FromHours(-6)), zone, new TimeOnly(2, 30)));
    }
}
