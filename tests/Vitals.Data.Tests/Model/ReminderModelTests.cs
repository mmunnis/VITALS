using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Model;

/// <summary>
/// The reminders' tables (sub-project 5 spec 3 "5b"): the items, their acknowledgements, the digests with their items, and
/// the runs, one a day.
/// </summary>
public sealed class ReminderModelTests : RecordTestBase
{
    private static ReminderItemEntity Item(Guid recordId, DateOnly dueOn, bool open = true) => new()
    {
        RecordId = recordId,
        SystemId = recordId,
        Subject = ReminderSubject.Expiry,
        FieldKey = "renewalDate",
        Kind = WatchKind.Date,
        Name = "Renewal date",
        DueOn = dueOn,
        OpenKey = open ? ReminderItemEntity.KeyOf(ReminderSubject.Expiry, recordId, "renewalDate", null, dueOn) : null,
        OpenedAt = TestData.Now,
    };

    private static ReminderRunEntity Run(DateOnly day) => new() { Day = day, Owner = "vitals-app-01/42/abc", Server = "vitals-app-01", StartedAt = TestData.Now, LeaseUntil = TestData.Now.AddMinutes(2) };

    [Fact]
    public async Task A_thing_has_one_open_item_and_any_number_of_closed_ones()
    {
        var system = await CreateSystemAsync();
        await using (var db = Context())
        {
            db.ReminderItems.AddRange(Item(system.Id, Today), Item(system.Id, Today, open: false), Item(system.Id, Today, open: false), Item(system.Id, Today.AddDays(1)));
            await db.SaveChangesAsync();
        }

        await using (var db = Context())
        {
            db.ReminderItems.Add(Item(system.Id, Today));
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        await using var read = Context();
        Assert.Equal(4, await read.ReminderItems.CountAsync());
        Assert.Equal($"Expiry:{system.Id:N}:renewalDate::{Today:yyyy-MM-dd}", (await read.ReminderItems.FirstAsync(i => i.OpenKey != null && i.DueOn == Today)).OpenKey);
    }

    [Fact]
    public async Task A_day_has_one_run()
    {
        await using (var db = Context())
        {
            db.ReminderRuns.AddRange(Run(Today), Run(Today.AddDays(-1)));
            await db.SaveChangesAsync();
        }

        await using var again = Context();
        again.ReminderRuns.Add(Run(Today));
        await Assert.ThrowsAsync<DbUpdateException>(() => again.SaveChangesAsync());
    }

    [Fact]
    public async Task A_digest_keeps_its_message_its_items_and_their_acknowledgements_their_record()
    {
        var system = await CreateSystemAsync();
        var item = Item(system.Id, Today);
        var run = Run(Today);
        var delivery = new ReminderDeliveryEntity
        {
            RunId = run.Id,
            Email = "marcus.lee@riverton.example",
            Name = "Marcus Lee",
            CreatedAt = TestData.Now,
            Subject = "VITALS: 1 thing needs attention on Harbor HR",
            TextBody = new string('t', 20_000),
            HtmlBody = new string('h', 60_000),
        };
        await using (var db = Context())
        {
            db.AddRange(item, run, delivery);
            db.ReminderDeliveryItems.Add(new ReminderDeliveryItemEntity { DeliveryId = delivery.Id, ReminderId = item.Id, Window = 90, Ordinal = 1 });
            db.ReminderAcknowledgements.Add(new ReminderAcknowledgementEntity { ReminderId = item.Id, RecordId = system.Id, At = TestData.Now, UserName = "Dana Whitfield", Note = "Renewal requested.", Window = 90, QuietUntil = Today.AddDays(60) });
            await db.SaveChangesAsync();
        }

        await using (var db = Context())
        {
            db.ReminderItems.Add(Item(Guid.CreateVersion7(), Today.AddDays(5)));
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        await using var read = Context();
        var stored = await read.ReminderDeliveries.SingleAsync();
        Assert.Equal((ReminderDeliveryState.Pending, 0, 20_000, 60_000), (stored.State, stored.Attempts, stored.TextBody.Length, stored.HtmlBody.Length));
        Assert.Equal((item.Id, 90, 1), await read.ReminderDeliveryItems.Select(i => ValueTuple.Create(i.ReminderId, i.Window, i.Ordinal)).SingleAsync());
        Assert.Equal(system.Id, (await read.ReminderAcknowledgements.SingleAsync()).RecordId);
    }
}
