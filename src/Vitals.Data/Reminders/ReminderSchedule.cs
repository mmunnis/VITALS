namespace Vitals.Data.Reminders;

/// <summary>
/// When the daily run happens (sub-project 5 spec 3 "5b"): at the run time, in the server's own time zone, each day. A
/// run is due once today's run time has passed and today's run hasn't happened, so a server that was down at the run
/// time runs it when it starts; a day missed altogether isn't made up the next morning (that day's run sends whatever
/// is due by then). A run is named by the UTC day of its scheduled time, so servers agree on it whatever their time
/// zones, and a day never has two.
/// </summary>
public static class ReminderSchedule
{
    /// <summary>Today's scheduled time, as a UTC instant, when it has passed; null before it.</summary>
    public static DateTimeOffset? Passed(DateTimeOffset now, TimeZoneInfo zone, TimeOnly runAt)
    {
        ArgumentNullException.ThrowIfNull(zone);
        var scheduled = Scheduled(DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime), zone, runAt);
        return scheduled <= now ? scheduled : null;
    }

    /// <summary>The run's name: the UTC day of its scheduled time.</summary>
    public static DateOnly DayOf(DateTimeOffset scheduled) => DateOnly.FromDateTime(scheduled.UtcDateTime);

    /// <summary>The next scheduled time after <paramref name="now"/> (today's when it hasn't passed, otherwise tomorrow's).</summary>
    public static DateTimeOffset Next(DateTimeOffset now, TimeZoneInfo zone, TimeOnly runAt)
    {
        ArgumentNullException.ThrowIfNull(zone);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        var scheduled = Scheduled(today, zone, runAt);
        return scheduled > now ? scheduled : Scheduled(today.AddDays(1), zone, runAt);
    }

    /// <summary>The instant <paramref name="runAt"/> happens on <paramref name="day"/> in <paramref name="zone"/>; a time a clock change skips is taken an hour later.</summary>
    private static DateTimeOffset Scheduled(DateOnly day, TimeZoneInfo zone, TimeOnly runAt)
    {
        var local = day.ToDateTime(runAt, DateTimeKind.Unspecified);
        while (zone.IsInvalidTime(local))
        {
            local = local.AddHours(1);
        }

        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }
}
