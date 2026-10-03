using Vitals.Core.Reviews;

namespace Vitals.Core.Tests.Reviews;

public class ReviewScheduleTests
{
    private static readonly DateTime Created = new(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Uses_the_last_review_and_the_class_cycle()
    {
        var reviewed = new DateTime(2026, 8, 23, 15, 30, 0, DateTimeKind.Utc);
        Assert.Equal(new DateOnly(2026, 11, 21), ReviewSchedule.NextReviewDue(reviewed, Created, classCycleDays: 90, defaultCycleDays: 365));
    }

    [Fact]
    public void Falls_back_to_creation_date_when_never_reviewed()
    {
        Assert.Equal(new DateOnly(2026, 4, 1), ReviewSchedule.NextReviewDue(null, Created, classCycleDays: 90, defaultCycleDays: 365));
    }

    [Fact]
    public void Falls_back_to_the_default_cycle_without_a_class()
    {
        Assert.Equal(new DateOnly(2027, 1, 1), ReviewSchedule.NextReviewDue(null, Created, classCycleDays: null, defaultCycleDays: 365));
    }
}
