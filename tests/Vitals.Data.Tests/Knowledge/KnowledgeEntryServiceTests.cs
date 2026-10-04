using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Records;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Knowledge;

public sealed class KnowledgeEntryServiceTests : RecordTestBase
{
    private static KnowledgeEntryInput Entry(string title = "Payroll export fails after password rotation") => new()
    {
        Title = title,
        Symptoms = "<p>The nightly file is missing.</p>",
        Solution = "<p>Update the SFTP password in the vault.</p>",
    };

    private KnowledgeEntryService Service(VitalsDbContext db) => new(db, Registry, Clock, User);

    private async Task<KnowledgeEntryDetails> CreateAsync(Guid recordId, KnowledgeEntryInput? input = null)
    {
        await using var db = Database.CreateContext();
        var result = await Service(db).CreateAsync(recordId, input ?? Entry());
        Assert.True(result.IsOk, Describe(result));
        return result.Value!;
    }

    private async Task AddStoredEntryAsync(Guid recordId, long number)
    {
        await using var db = Database.CreateContext();
        db.KnowledgeEntries.Add(new KnowledgeEntryEntity
        {
            Number = number,
            RecordId = recordId,
            Title = $"Entry {number}",
            Solution = "<p>Fixed.</p>",
            CreatedAt = TestData.Now,
            CreatedBy = "Test",
            UpdatedAt = TestData.Now,
            UpdatedBy = "Test",
        });
        await db.SaveChangesAsync();
    }

    private async Task<long?> CounterAsync()
    {
        await using var db = Database.CreateContext();
        return await db.Counters.Where(c => c.Name == KnowledgeEntryService.CounterName).Select(c => (long?)c.Value).SingleOrDefaultAsync();
    }

    [Fact]
    public async Task Entries_are_numbered_from_the_counter_and_shown_as_KB_numbers()
    {
        var system = await CreateSystemAsync();

        var first = await CreateAsync(system.Id, new KnowledgeEntryInput
        {
            Title = " Payroll export fails ",
            Cause = "<p>Expired password<script>alert(1)</script></p>",
            Solution = "<p>Rotate it.</p>",
            Tags = [" payroll ", "", "SFTP", "Payroll"],
        });
        var second = await CreateAsync(system.Id);

        Assert.Equal((1L, "KB-0001", 2L, "KB-0002"), (first.Number, first.DisplayNumber, second.Number, second.DisplayNumber));
        Assert.Equal(("Payroll export fails", "<p>Expired password</p>", (string?)null), (first.Title, first.Cause, first.Symptoms));
        Assert.Equal(["payroll", "SFTP"], first.Tags);
        Assert.Equal((system.Id, "Harbor HR", RecordKind.System), (first.RecordId, first.RecordName, first.RecordKind));
        Assert.Equal((TestData.Now, "Michael Munnis"), (first.CreatedAt, first.CreatedBy));
        Assert.Equal(2L, await CounterAsync());
    }

    [Fact]
    public async Task A_missing_counter_starts_after_the_highest_stored_number()
    {
        var system = await CreateSystemAsync();
        await AddStoredEntryAsync(system.Id, 30);

        var entry = await CreateAsync(system.Id);

        Assert.Equal(31, entry.Number);
    }

    [Fact]
    public async Task When_the_counter_is_behind_the_stored_numbers_it_catches_up_and_the_next_number_is_taken()
    {
        var system = await CreateSystemAsync();
        foreach (var number in new long[] { 1, 2, 3 })
        {
            await AddStoredEntryAsync(system.Id, number);
        }

        await using (var db = Database.CreateContext())
        {
            db.Counters.Add(new CounterEntity { Name = KnowledgeEntryService.CounterName, Value = 0 });
            await db.SaveChangesAsync();
        }

        var entry = await CreateAsync(system.Id);

        Assert.Equal(4, entry.Number);
        Assert.Equal(4L, await CounterAsync());
    }

    [Fact]
    public async Task A_number_clash_retry_writes_one_audit_event_with_the_final_number()
    {
        var system = await CreateSystemAsync();
        foreach (var number in new long[] { 1, 2, 3 })
        {
            await AddStoredEntryAsync(system.Id, number);
        }

        await using (var db = Database.CreateContext())
        {
            db.Counters.Add(new CounterEntity { Name = KnowledgeEntryService.CounterName, Value = 0 });
            await db.SaveChangesAsync();
        }

        KnowledgeEntryDetails entry;
        await using (var db = Context())
        {
            var created = await Service(db).CreateAsync(system.Id, Entry("Retried entry"));
            Assert.True(created.IsOk, Describe(created));
            entry = created.Value!;
        }

        Assert.Equal(4, entry.Number);
        var events = (await AuditEventsAsync()).Where(e => e.EntityType == "KnowledgeEntry" && e.EntityId == entry.Id.ToString()).ToList();
        var written = Assert.Single(events);
        Assert.Equal(AuditAction.Create, written.Action);
        Assert.Equal(4, System.Text.Json.Nodes.JsonNode.Parse(written.Changes)!["number"]!["new"]!.GetValue<long>());
    }

    [Fact]
    public async Task A_database_error_that_is_not_a_number_clash_is_rethrown_and_nothing_is_kept()
    {
        var system = await CreateSystemAsync();
        await CreateAsync(system.Id);

        await using (var db = Database.CreateContext(new ThrowOnSave()))
        {
            await Assert.ThrowsAsync<DbUpdateException>(() => Service(db).CreateAsync(system.Id, Entry()));
        }

        await using var read = Database.CreateContext();
        Assert.Equal(1, await read.KnowledgeEntries.CountAsync());
        Assert.Equal(1L, await CounterAsync());
    }

    [Fact]
    public async Task Title_and_solution_are_required_and_rich_text_is_checked()
    {
        var system = await CreateSystemAsync();

        await using var db = Database.CreateContext();
        var empty = await Service(db).CreateAsync(system.Id, new KnowledgeEntryInput { Title = " ", Solution = "<p> </p>" });
        var tooLong = await Service(db).CreateAsync(system.Id, new KnowledgeEntryInput
        {
            Title = new string('t', 301),
            Symptoms = "<p>" + new string('s', 200_001) + "</p>",
            Solution = "<p>Fixed.</p>",
            Tags = ["ok", new string('x', 101)],
        });

        Assert.Equal([new FieldError("title", "Enter a title."), new FieldError("solution", "Enter the solution.")], empty.Errors);
        Assert.Equal(
            [
                new FieldError("title", "Use at most 300 characters."),
                new FieldError("symptoms", "This text is too long."),
                new FieldError("tags[1]", "Use at most 100 characters."),
            ],
            tooLong.Errors);
        Assert.Empty(await db.KnowledgeEntries.ToListAsync());
    }

    [Fact]
    public async Task Entries_need_an_existing_record_that_is_not_archived()
    {
        var system = await CreateSystemAsync();
        await using (var db = Database.CreateContext())
        {
            Assert.True((await Records(db).ArchiveAsync(system.Id)).IsOk);
        }

        await using var context = Database.CreateContext();
        var missing = await Service(context).CreateAsync(Guid.NewGuid(), Entry());
        var archived = await Service(context).CreateAsync(system.Id, Entry());

        Assert.Equal((OperationStatus.NotFound, "This system or component does not exist."), (missing.Status, missing.Message));
        Assert.Equal(OperationStatus.Conflict, archived.Status);
    }

    [Fact]
    public async Task Adding_an_entry_never_conflicts_with_an_open_edit_of_its_record()
    {
        var system = await CreateSystemAsync();
        await CreateAsync(system.Id);

        await using var db = Database.CreateContext();
        var edit = await Records(db).UpdateAsync(system.Id, Edit(system) with { ShortDescription = "HR and payroll." });

        Assert.True(edit.IsOk, Describe(edit));
    }

    [Fact]
    public async Task An_update_needs_the_current_stamp_and_issues_a_new_one()
    {
        var system = await CreateSystemAsync();
        var created = await CreateAsync(system.Id);
        Clock.Advance(TimeSpan.FromDays(1));

        await using var db = Database.CreateContext();
        var updated = await Service(db).UpdateAsync(created.Id, Entry("Payroll export fails") with { ConcurrencyStamp = created.ConcurrencyStamp });
        var stale = await Service(db).UpdateAsync(created.Id, Entry("Payroll export broken") with { ConcurrencyStamp = created.ConcurrencyStamp });

        Assert.Equal(("Payroll export fails", 1L, TestData.Now.AddDays(1)), (updated.Value!.Title, updated.Value.Number, updated.Value.UpdatedAt));
        Assert.NotEqual(created.ConcurrencyStamp, updated.Value.ConcurrencyStamp);
        Assert.Equal((OperationStatus.Conflict, updated.Value.ConcurrencyStamp), (stale.Status, stale.CurrentStamp));
    }

    [Fact]
    public async Task A_rival_update_that_lands_first_is_a_conflict_that_carries_its_stamp()
    {
        var system = await CreateSystemAsync();
        var created = await CreateAsync(system.Id);
        Guid rivalStamp = default;
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = Database.CreateContext();
            rivalStamp = (await Service(other).UpdateAsync(created.Id, Entry("Rival title") with { ConcurrencyStamp = created.ConcurrencyStamp })).Value!.ConcurrencyStamp;
        });

        await using (var db = Database.CreateContext(rival))
        {
            var result = await Service(db).UpdateAsync(created.Id, Entry("My title") with { ConcurrencyStamp = created.ConcurrencyStamp });

            Assert.Equal((OperationStatus.Conflict, rivalStamp), (result.Status, result.CurrentStamp));
        }

        await using var read = Database.CreateContext();
        Assert.Equal("Rival title", (await read.KnowledgeEntries.SingleAsync()).Title);
    }

    [Fact]
    public async Task Deleting_removes_the_entry_and_its_number_is_not_reused()
    {
        var system = await CreateSystemAsync();
        var created = await CreateAsync(system.Id);

        await using (var db = Database.CreateContext())
        {
            Assert.Equal(created.Id, (await Service(db).DeleteAsync(created.Id)).Value);
            Assert.Equal(OperationStatus.NotFound, (await Service(db).DeleteAsync(created.Id)).Status);
            Assert.Equal(OperationStatus.NotFound, (await Service(db).GetAsync(created.Id)).Status);
        }

        Assert.Equal(2, (await CreateAsync(system.Id)).Number);
    }

    [Fact]
    public async Task A_systems_list_can_include_its_components_entries_tagged_with_their_component()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var retired = await CreateComponentAsync(system.Id, ComponentInput("Old feed"));
        await CreateAsync(system.Id, Entry("System entry"));
        await CreateAsync(feed.Id, Entry("Feed entry"));
        await CreateAsync(retired.Id, Entry("Retired entry"));
        await using (var db = Database.CreateContext())
        {
            Assert.True((await Records(db).ArchiveAsync(retired.Id)).IsOk);
        }

        await using var context = Database.CreateContext();
        var own = (await Service(context).ListForRecordAsync(system.Id)).Value!;
        var all = (await Service(context).ListForRecordAsync(system.Id, includeComponents: true)).Value!;
        var missing = await Service(context).ListForRecordAsync(Guid.NewGuid());

        Assert.Equal(["System entry"], own.Select(e => e.Title));
        Assert.Equal(
            [("KB-0002", "Feed entry", "Payroll export feed"), ("KB-0001", "System entry", "Harbor HR")],
            all.Select(e => (e.DisplayNumber, e.Title, e.RecordName)));
        Assert.Equal(OperationStatus.NotFound, missing.Status);
    }

    [Fact]
    public async Task A_components_list_can_include_its_sub_components_entries()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var file = await CreateComponentAsync(system.Id, ComponentInput("Roster file", feed.Id));
        await CreateAsync(feed.Id, Entry("Feed entry"));
        await CreateAsync(file.Id, Entry("File entry"));

        await using var db = Database.CreateContext();
        var all = (await Service(db).ListForRecordAsync(feed.Id, includeComponents: true)).Value!;

        Assert.Equal(["File entry", "Feed entry"], all.Select(e => e.Title));
    }
}
