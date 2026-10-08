using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Reminders;

namespace Vitals.Data.Tests.Reminders;

/// <summary>The planner's rules (sub-project 5 spec 6, "Planner"), without a database: today is Saturday, October 3, 2026.</summary>
public sealed class ReminderPlannerTests
{
    private static readonly DateOnly Today = new(2026, 10, 3);
    private static readonly ReminderRules Rules = new([90, 30, 7], 7);
    private static readonly Guid Harbor = Guid.CreateVersion7();
    private static readonly Guid Feed = Guid.CreateVersion7();
    private static readonly Guid Cert = Guid.CreateVersion7();

    private static PlannedRecord HarborRecord(DateOnly? due = null) => new(Harbor, Harbor, "Harbor HR", due ?? Today.AddDays(49));

    private static PlannedRecord FeedRecord(DateOnly? due = null) => new(Feed, Harbor, "Payroll export feed", due ?? Today.AddDays(100));

    private static PlannedWatch Watch(int daysLeft, Guid? record = null, Guid? item = null) =>
        new(record ?? Harbor, Harbor, "certificates", item ?? Cert, WatchKind.Certificate, "harbor.riverton.example (TLS)", Today.AddDays(daysLeft));

    private static PlannedItem Open(int daysLeft, int? sent = null, int? acknowledged = null, Guid? id = null) =>
        new(id ?? Guid.CreateVersion7(), ReminderSubject.Expiry, Harbor, "certificates", Cert, Today.AddDays(daysLeft), sent, sent is null ? 0 : 1, sent is null ? null : Today.AddDays(-10), acknowledged);

    private static readonly PlannedContact[] HarborPeople =
    [
        new(Harbor, RecordContactRole.Owner, "Dana Whitfield", "dana.whitfield@riverton.example"),
        new(Harbor, RecordContactRole.Internal, "HRIS Team", "hris@riverton.example"),
        new(Harbor, RecordContactRole.External, "Northwind Support Desk", "support@northwind.example"),
    ];

    private static ReminderPlan Plan(IReadOnlyList<PlannedWatch> watches, IReadOnlyList<PlannedItem>? items = null, IReadOnlyList<PlannedRecord>? records = null, IReadOnlyList<PlannedContact>? contacts = null, ReminderRules? rules = null) =>
        ReminderPlanner.Plan(Today, rules ?? Rules, records ?? [HarborRecord()], watches, contacts ?? HarborPeople, items ?? []);

    [Theory]
    [InlineData(91, null)]
    [InlineData(90, 90)]
    [InlineData(31, 90)]
    [InlineData(30, 30)]
    [InlineData(8, 30)]
    [InlineData(7, 7)]
    [InlineData(1, 7)]
    [InlineData(0, 0)]
    [InlineData(-3, 0)]
    public void A_date_is_in_the_smallest_window_it_has_crossed(int daysLeft, int? window)
    {
        Assert.Equal(window, ReminderPlanner.WindowOf(daysLeft, Rules.Windows));
    }

    [Theory]
    [InlineData(90, 90)]
    [InlineData(30, 30)]
    [InlineData(7, 7)]
    [InlineData(0, 0)]
    public void A_new_date_opens_an_item_and_is_due_at_its_window(int daysLeft, int window)
    {
        var plan = Plan([Watch(daysLeft)]);

        var opened = Assert.Single(plan.Opened);
        Assert.Equal((ReminderSubject.Expiry, Harbor, "certificates", Cert, Today.AddDays(daysLeft)), (opened.Subject, opened.RecordId, opened.FieldKey, opened.ItemId, opened.DueOn));
        var due = Assert.Single(plan.Due);
        Assert.Equal((opened.Id, window, 1), (due.ItemId, due.Window, due.Ordinal));
    }

    [Fact]
    public void A_date_further_away_than_the_first_window_opens_nothing()
    {
        var plan = Plan([Watch(91)]);

        Assert.Equal((0, 0, 0, 0), (plan.Opened.Count, plan.Closed.Count, plan.Moved.Count, plan.Due.Count));
    }

    [Fact]
    public void A_date_first_seen_20_days_ahead_gets_one_reminder_at_30_days_not_two()
    {
        var plan = Plan([Watch(20)]);

        Assert.Equal(30, Assert.Single(plan.Due).Window);
    }

    [Fact]
    public void An_expired_date_gets_its_last_reminder_once()
    {
        var first = Plan([Watch(-3)], [Open(-3, sent: 7)]);
        var after = Plan([Watch(-3)], [Open(-3, sent: 0)]);

        Assert.Equal(0, Assert.Single(first.Due).Window);
        Assert.Empty(after.Due);
        Assert.Null(ReminderPlanner.ExpiryNext(Today, Today.AddDays(-3), 0, null, Rules.Windows));
    }

    [Theory]
    [InlineData(12, 30, null)]
    [InlineData(29, 30, null)]
    [InlineData(31, 90, null)]
    [InlineData(5, 0, null)]
    public void A_window_whose_reminder_went_isnt_sent_again(int daysLeft, int sent, int? due)
    {
        Assert.Equal(due, Plan([Watch(daysLeft)], [Open(daysLeft, sent: sent)]).Due.SingleOrDefault()?.Window);
    }

    [Fact]
    public void The_next_window_s_reminder_goes_when_the_date_reaches_it()
    {
        var plan = Plan([Watch(7)], [Open(7, sent: 30)]);

        var due = Assert.Single(plan.Due);
        Assert.Equal((7, 2), (due.Window, due.Ordinal));
        Assert.Empty(plan.Opened);
    }

    [Fact]
    public void An_acknowledgement_quiets_a_date_until_its_next_window()
    {
        Assert.Empty(Plan([Watch(12)], [Open(12, sent: 90, acknowledged: 30)]).Due);
        Assert.Empty(Plan([Watch(8)], [Open(8, acknowledged: 30)]).Due);
        Assert.Equal(7, Assert.Single(Plan([Watch(7)], [Open(7, sent: 90, acknowledged: 30)]).Due).Window);
        Assert.Equal(new NextReminder(7, Today.AddDays(5)), ReminderPlanner.ExpiryNext(Today, Today.AddDays(12), 90, 30, Rules.Windows));
        Assert.Equal(new NextReminder(0, Today.AddDays(6)), ReminderPlanner.ExpiryNext(Today, Today.AddDays(6), 30, 7, Rules.Windows));
    }

    [Fact]
    public void The_next_reminder_is_today_when_due_and_the_first_window_before_any()
    {
        Assert.Equal(new NextReminder(30, Today), ReminderPlanner.ExpiryNext(Today, Today.AddDays(12), 90, null, Rules.Windows));
        Assert.Equal(new NextReminder(90, Today.AddDays(10)), ReminderPlanner.ExpiryNext(Today, Today.AddDays(100), null, null, Rules.Windows));
        Assert.Equal(new NextReminder(7, Today.AddDays(5)), ReminderPlanner.ExpiryNext(Today, Today.AddDays(12), 30, null, Rules.Windows));
    }

    [Fact]
    public void Windows_follow_the_settings()
    {
        var rules = new ReminderRules([60, 14], 7);

        Assert.Equal([60, 14, 0], ReminderPlanner.Ladder(rules.Windows));
        Assert.Equal(14, Assert.Single(Plan([Watch(12)], [Open(12, sent: 30)], rules: rules).Due).Window);
        Assert.Equal(60, Assert.Single(Plan([Watch(45)], rules: rules).Due).Window);
    }

    [Fact]
    public void A_changed_date_closes_its_item_as_renewed_and_its_new_date_starts_afresh()
    {
        var old = Open(12, sent: 30);

        var plan = Plan([Watch(80)], [old]);

        Assert.Equal(new ClosedItem(old.Id, ReminderClosedReason.Renewed, Today.AddDays(80)), Assert.Single(plan.Closed));
        Assert.Equal(Today.AddDays(80), Assert.Single(plan.Opened).DueOn);
        Assert.Equal(90, Assert.Single(plan.Due).Window);
    }

    [Fact]
    public void A_date_that_goes_closes_its_item_as_removed_and_an_archived_record_closes_all_of_them()
    {
        var removed = Open(12, sent: 30);
        var review = new PlannedItem(Guid.CreateVersion7(), ReminderSubject.Review, Harbor, null, null, Today.AddDays(-15), SentCount: 2, LastSentOn: Today.AddDays(-1));

        var gone = Plan([], [removed]);
        var archived = Plan([Watch(12)], [Open(12, sent: 30, id: removed.Id), review], records: []);

        Assert.Equal(new ClosedItem(removed.Id, ReminderClosedReason.Removed), Assert.Single(gone.Closed));
        Assert.Equal([new ClosedItem(removed.Id, ReminderClosedReason.Archived), new ClosedItem(review.Id, ReminderClosedReason.Archived)], archived.Closed);
        Assert.Empty(archived.Opened);
        Assert.Empty(archived.Due);
    }

    [Fact]
    public void A_review_is_due_the_day_after_its_date_then_every_repeat_until_it_is_reviewed()
    {
        var dueOn = Today.AddDays(-1);
        var first = Plan([], records: [HarborRecord(dueOn)]);
        var opened = Assert.Single(first.Opened);
        Assert.Equal((ReminderSubject.Review, dueOn, "Harbor HR"), (opened.Subject, opened.DueOn, opened.Name));
        Assert.Equal((null, 1), (Assert.Single(first.Due).Window, first.Due[0].Ordinal));

        PlannedItem Item(int sentDaysAgo, int count) => new(opened.Id, ReminderSubject.Review, Harbor, null, null, dueOn, SentCount: count, LastSentOn: Today.AddDays(-sentDaysAgo));

        Assert.Empty(Plan([], [Item(6, 1)], [HarborRecord(dueOn)]).Due);
        Assert.Equal(3, Assert.Single(Plan([], [Item(7, 2)], [HarborRecord(dueOn)]).Due).Ordinal);
        Assert.Empty(Plan([], records: [HarborRecord(Today)]).Opened);
    }

    [Fact]
    public void An_acknowledged_review_is_quiet_until_its_day()
    {
        var dueOn = Today.AddDays(-15);
        var quiet = new PlannedItem(Guid.CreateVersion7(), ReminderSubject.Review, Harbor, null, null, dueOn, SentCount: 3, LastSentOn: Today.AddDays(-8), QuietUntil: Today.AddDays(4));

        Assert.Empty(Plan([], [quiet], [HarborRecord(dueOn)]).Due);
        Assert.Equal(new NextReminder(null, Today.AddDays(4)), ReminderPlanner.ReviewNext(Today, dueOn, 3, Today.AddDays(-8), Today.AddDays(4), 7));
        Assert.Equal(new NextReminder(null, Today.AddDays(5)), ReminderPlanner.ReviewNext(Today, Today.AddDays(4), 0, null, null, 7));
    }

    [Fact]
    public void A_review_date_that_moves_closes_its_item()
    {
        var item = new PlannedItem(Guid.CreateVersion7(), ReminderSubject.Review, Harbor, null, null, Today.AddDays(-15), SentCount: 1, LastSentOn: Today.AddDays(-14));

        var plan = Plan([], [item], [HarborRecord(Today.AddDays(75))]);

        Assert.Equal(new ClosedItem(item.Id, ReminderClosedReason.Rescheduled), Assert.Single(plan.Closed));
        Assert.Empty(plan.Opened);
    }

    [Fact]
    public void A_review_date_that_moves_while_still_past_keeps_its_item_and_its_reminders()
    {
        var item = new PlannedItem(Guid.CreateVersion7(), ReminderSubject.Review, Harbor, null, null, Today.AddDays(-15), SentCount: 2, LastSentOn: Today.AddDays(-1), QuietUntil: Today.AddDays(5));

        var plan = Plan([], [item], [HarborRecord(Today.AddDays(-5))]);

        Assert.Equal(new MovedItem(item.Id, Today.AddDays(-5)), Assert.Single(plan.Moved));
        Assert.Empty(plan.Closed);
        Assert.Empty(plan.Opened);
        Assert.Empty(plan.Due);
    }

    [Fact]
    public void Reminders_go_to_the_owner_and_internal_contacts_never_an_external_one()
    {
        var recipients = Assert.Single(Plan([Watch(30)]).Due).Recipients;

        Assert.Equal(
            [
                new Recipient("dana.whitfield@riverton.example", "Dana Whitfield", RecordContactRole.Owner, Harbor),
                new Recipient("hris@riverton.example", "HRIS Team", RecordContactRole.Internal, Harbor),
            ],
            recipients);
    }

    [Fact]
    public void A_component_s_reminders_go_to_its_people_and_its_system_s_each_address_once()
    {
        PlannedContact[] people =
        [
            .. HarborPeople,
            new(Feed, RecordContactRole.Internal, "Priya Raman", "Priya.Raman@Riverton.example"),
            new(Feed, RecordContactRole.Internal, "HRIS Team (feed)", "HRIS@riverton.example"),
            new(Feed, RecordContactRole.External, "Northwind", "feed@northwind.example"),
            new(Feed, RecordContactRole.Internal, "No address", null),
            new(Feed, RecordContactRole.Internal, "Not an address", "priya"),
        ];

        var plan = Plan([Watch(30, Feed)], records: [HarborRecord(), FeedRecord()], contacts: people);

        Assert.Equal(
            ["priya.raman@riverton.example", "hris@riverton.example", "dana.whitfield@riverton.example"],
            Assert.Single(plan.Due).Recipients.Select(r => r.Email));
        Assert.Equal([Feed, Feed, Harbor], plan.Due[0].Recipients.Select(r => r.FoundOn));
    }

    [Fact]
    public void An_item_with_nobody_to_send_to_stays_due()
    {
        var plan = Plan([Watch(30)], contacts: [new(Harbor, RecordContactRole.External, "Northwind Support Desk", "support@northwind.example")]);

        Assert.Single(plan.Opened);
        Assert.Empty(plan.Due);
    }

    [Fact]
    public void Two_dates_on_one_record_are_two_items()
    {
        var plan = Plan([Watch(30), Watch(5, item: Guid.CreateVersion7())]);

        Assert.Equal([30, 7], plan.Due.Select(d => d.Window).Order().Reverse());
    }
}
