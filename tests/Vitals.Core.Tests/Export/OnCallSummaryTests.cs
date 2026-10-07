using Vitals.Core.Export;

namespace Vitals.Core.Tests.Export;

/// <summary>The on-call summary's watch tags, as the on-call panel words and colours them (sub-project 2 spec 3).</summary>
public class OnCallSummaryTests
{
    private static readonly DateOnly Today = new(2026, 10, 3);

    [Theory]
    [InlineData(-3, "expired", true)]
    [InlineData(0, "0 d", true)]
    [InlineData(7, "7 d", true)]
    [InlineData(8, "8 d", false)]
    [InlineData(28, "28 d", false)]
    public void A_watch_tag_counts_days_and_turns_red_within_a_week(int days, string text, bool critical)
    {
        var watch = new OnCallWatch(CardKind.Secret, "svc_harbor_sftp", Today.AddDays(days), "Payroll export feed");

        Assert.Equal(("Secret", text, critical), (watch.KindText, watch.DaysText(Today), watch.IsCritical(Today)));
    }

    [Fact]
    public void The_summary_lists_three_problems_and_watches_30_days() =>
        Assert.Equal((3, 30, "Cert"), (OnCallSummary.ProblemCount, OnCallSummary.WatchDays, new OnCallWatch(CardKind.Certificate, "x", Today, null).KindText));
}
