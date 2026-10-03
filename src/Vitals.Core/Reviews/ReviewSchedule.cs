namespace Vitals.Core.Reviews;

public static class ReviewSchedule
{
    /// <summary>
    /// NextReviewDue = (last review, or creation if never reviewed) + the class's review cycle,
    /// or the default cycle when the class has none. Components pass their system's class cycle.
    /// Dates are UTC calendar dates; callers pass UTC timestamps.
    /// </summary>
    public static DateOnly NextReviewDue(DateTime? lastReviewedAtUtc, DateTime createdAtUtc, int? classCycleDays, int defaultCycleDays) =>
        DateOnly.FromDateTime(lastReviewedAtUtc ?? createdAtUtc).AddDays(classCycleDays ?? defaultCycleDays);
}
