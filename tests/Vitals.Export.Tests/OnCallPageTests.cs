using Vitals.Core.Export;
using Vitals.Data.Seeding;
using Vitals.Export.OnCall;
using Vitals.Export.Tests.Support;

namespace Vitals.Export.Tests;

/// <summary>What one page of an on-call summary holds: clipped texts, capped lists, "and N more in VITALS" (spec 3 section 7a).</summary>
public sealed class OnCallPageTests(SampleExports samples) : IClassFixture<SampleExports>
{
    [Fact]
    public async Task Harbor_HR_fits_with_everything_in_it()
    {
        var summary = await samples.BuildOnCallAsync(SampleData.HarborHr, ExportFormat.Html);

        var page = OnCallPage.Fit(summary, ExportTheme.Default);

        Assert.Equal((4, 0, 5, 0, 3, 0, 2, 0), (page.Contacts.Count, page.MoreContacts, page.ServerCount, page.MoreServers, page.Problems.Count, page.MoreProblems, page.Watch.Count, page.MoreWatch));
    }

    [Fact]
    public void The_first_step_holds_the_samples_five_contacts_eight_servers_and_three_problems()
    {
        var page = OnCallPage.At(OnCallPdfTests.Worst(), OnCallPage.Levels[0]);

        Assert.Equal((5, 15, 8, 22, 3, 0, 4, 6, 5, 7), (page.Contacts.Count, page.MoreContacts, page.ServerCount - page.MoreServers, page.MoreServers, page.Problems.Count, page.MoreProblems, page.Watch.Count, page.MoreWatch, page.Needs!.Count, page.MoreNeeds));
        Assert.Equal(["Production · 10 servers", "Production server", "Production server", "Production server", "Production server", "Production server", "Production server", "Production server", "Production server"],
            page.Servers!.Rows.Select(r => r is ExportGroupRow g ? $"{g.Label} · {g.Note}" : "Production server"));
        Assert.Equal("and 22 more in VITALS", OnCallPage.More(page.MoreServers));
    }

    [Fact]
    public void Each_step_holds_less_than_the_one_before()
    {
        var levels = OnCallPage.Levels;

        Assert.All(levels.Zip(levels.Skip(1)), pair => Assert.True(
            pair.First.Contacts >= pair.Second.Contacts && pair.First.Servers >= pair.Second.Servers && pair.First.Problems >= pair.Second.Problems
            && pair.First.Watch >= pair.Second.Watch && pair.First.Needs >= pair.Second.Needs && pair.First.Fix > pair.Second.Fix));
    }

    [Fact]
    public void Texts_are_clipped_to_what_a_page_holds()
    {
        var clipped = OnCallPage.Clip(OnCallPdfTests.Worst());

        Assert.InRange(clipped.Name.Length, 60, 64);
        Assert.EndsWith("…", clipped.Name, StringComparison.Ordinal);
        Assert.True(clipped.ShortDescription!.Length <= 160);
        Assert.True(clipped.Contacts[0].Name.Length <= 50);
        Assert.True(ExportValues.PlainText(((ExportDataRow)clipped.Servers!.Rows[1]).Cells[2]).Length <= 60);
    }

    [Fact]
    public void The_last_steps_clip_every_text_to_half_its_length_but_not_a_phone_number()
    {
        var worst = OnCallPdfTests.Worst();

        var page = OnCallPage.At(OnCallPage.Clip(worst), OnCallPage.Levels[^1]);

        Assert.Equal((true, true, false), (OnCallPage.Levels[^1].Short, OnCallPage.Levels[^2].Short, OnCallPage.Levels[^3].Short));
        Assert.InRange(page.Summary.Name.Length, 28, 32);
        Assert.True(page.Summary.ShortDescription!.Length <= 80);
        Assert.True(page.Contacts[0].Name.Length <= 25);
        Assert.Equal(OnCallPage.Clip(worst).Contacts[0].Phone, page.Contacts[0].Phone);
    }

    [Fact]
    public void A_fix_is_cut_at_its_length_with_an_ellipsis_and_never_inside_a_surrogate_pair()
    {
        IReadOnlyList<ExportInline> fix = [new TextRun("Run "), new TextRun("w32tm /resync", TextStyle.Code), new TextRun(" on hrapp-p01 😀😀 and check the offset.")];

        Assert.Equal("Run w32tm /resync on hrapp-p01 😀😀 and check the offset.", ExportValues.PlainText(OnCallPage.ClipInlines(fix, 200)));
        Assert.Equal("Run w32tm /resy…", ExportValues.PlainText(OnCallPage.ClipInlines(fix, 16)));
        Assert.Equal(new TextRun("w32tm /resy…", TextStyle.Code), OnCallPage.ClipInlines(fix, 16)[1]);
        Assert.Equal("Run w32tm /resync on hrapp-p01…", ExportValues.PlainText(OnCallPage.ClipInlines(fix, 33)));
    }
}
