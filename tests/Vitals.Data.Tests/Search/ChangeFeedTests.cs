using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Vitals.Core.Search;
using Vitals.Data.Attachments;
using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Reviews;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Search;

/// <summary>
/// The change feed (sub-project 4 spec 4 and 6): every change search shows writes a row in the same save, so it commits
/// or rolls back with the change.
/// </summary>
public sealed class ChangeFeedTests : RecordTestBase, IDisposable
{
    private readonly string _attachments = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");

    public void Dispose()
    {
        if (Directory.Exists(_attachments))
        {
            Directory.Delete(_attachments, recursive: true);
        }
    }

    private async Task<List<(SearchEntityKind Kind, Guid EntityId, Guid RecordId, SearchChangeKind Change)>> ChangesAsync(long after = 0)
    {
        await using var db = Database.CreateContext();
        var rows = await db.SearchChanges.AsNoTracking().Where(c => c.Sequence > after).OrderBy(c => c.Sequence).ToListAsync();
        Assert.All(rows, r => Assert.Equal(TestData.Now, r.At));
        return [.. rows.Select(r => (r.EntityKind, r.EntityId, r.RecordId, r.Change))];
    }

    private async Task<long> LastSequenceAsync()
    {
        await using var db = Database.CreateContext();
        return await db.SearchChanges.MaxAsync(c => (long?)c.Sequence) ?? 0;
    }

    [Fact]
    public async Task Creating_and_saving_systems_and_components_write_a_row_each()
    {
        var system = await CreateSystemAsync();
        await using (var db = Context())
        {
            Assert.True((await Records(db).UpdateAsync(system.Id, SystemInput("Harbor HR Cloud") with { ConcurrencyStamp = system.ConcurrencyStamp })).IsOk);
        }

        var component = await CreateComponentAsync(system.Id);

        Assert.Equal(
            [
                (SearchEntityKind.Record, system.Id, system.Id, SearchChangeKind.Created),
                (SearchEntityKind.Record, system.Id, system.Id, SearchChangeKind.Updated),
                (SearchEntityKind.Record, component.Id, component.Id, SearchChangeKind.Created),
            ],
            await ChangesAsync());
    }

    [Fact]
    public async Task Archiving_and_restoring_write_a_row_for_the_system_and_each_component()
    {
        var system = await CreateSystemAsync();
        var component = await CreateComponentAsync(system.Id);
        var before = await LastSequenceAsync();

        await using (var db = Context())
        {
            Assert.True((await Records(db).ArchiveAsync(system.Id)).IsOk);
        }

        await using (var db = Context())
        {
            Assert.True((await Records(db).RestoreAsync(system.Id)).IsOk);
        }

        var changes = await ChangesAsync(before);
        Assert.Equal(4, changes.Count);
        Assert.Equal(
            [(system.Id, SearchChangeKind.Updated), (component.Id, SearchChangeKind.Updated)],
            changes.Take(2).Select(c => (c.EntityId, c.Change)).OrderBy(c => c.EntityId == component.Id));
        Assert.Equal(changes.Take(2).ToHashSet(), changes.Skip(2).ToHashSet());
    }

    [Fact]
    public async Task Moving_a_component_and_upgrading_a_template_write_a_row()
    {
        var system = await CreateSystemAsync();
        var parent = await CreateComponentAsync(system.Id, ComponentInput("Interfaces"));
        var component = await CreateComponentAsync(system.Id);
        await using (var db = Database.CreateContext())
        {
            Assert.True((await Templates(db).SaveNewVersionAsync(SystemTemplateId, 1, Definition(SystemDefinition))).IsOk);
        }

        var before = await LastSequenceAsync();
        await using (var db = Context())
        {
            Assert.True((await Records(db).MoveAsync(component.Id, parent.Id, 0, component.ConcurrencyStamp)).IsOk);
        }

        await using (var db = Context())
        {
            Assert.True((await Records(db).UpgradeTemplateAsync(system.Id, system.ConcurrencyStamp)).IsOk);
        }

        Assert.Equal(
            [
                (SearchEntityKind.Record, component.Id, component.Id, SearchChangeKind.Updated),
                (SearchEntityKind.Record, system.Id, system.Id, SearchChangeKind.Updated),
            ],
            await ChangesAsync(before));
    }

    [Fact]
    public async Task A_review_changes_nothing_search_shows_and_writes_no_row()
    {
        var system = await CreateSystemAsync();
        var before = await LastSequenceAsync();

        await using (var db = Context())
        {
            Assert.True((await new ReviewService(db, TestServices.ReviewSchedule(db), Clock, User).AddAsync(system.Id, "Checked contacts.")).IsOk);
        }

        Assert.Empty(await ChangesAsync(before));
    }

    [Fact]
    public async Task Knowledge_entries_write_rows_with_their_record_when_created_changed_and_deleted()
    {
        var system = await CreateSystemAsync();
        var component = await CreateComponentAsync(system.Id);
        var before = await LastSequenceAsync();

        KnowledgeEntryDetails entry;
        await using (var db = Context())
        {
            entry = (await new KnowledgeEntryService(db, Registry, Clock, User).CreateAsync(component.Id, new() { Title = "Export fails", Solution = "<p>Restart it.</p>" })).Value!;
        }

        await using (var db = Context())
        {
            Assert.True((await new KnowledgeEntryService(db, Registry, Clock, User).UpdateAsync(entry.Id, new() { Title = "Export fails at 02:00", Solution = "<p>Restart it.</p>", ConcurrencyStamp = entry.ConcurrencyStamp })).IsOk);
        }

        await using (var db = Context())
        {
            Assert.True((await new KnowledgeEntryService(db, Registry, Clock, User).DeleteAsync(entry.Id)).IsOk);
        }

        Assert.Equal(
            [
                (SearchEntityKind.KnowledgeEntry, entry.Id, component.Id, SearchChangeKind.Created),
                (SearchEntityKind.KnowledgeEntry, entry.Id, component.Id, SearchChangeKind.Updated),
                (SearchEntityKind.KnowledgeEntry, entry.Id, component.Id, SearchChangeKind.Deleted),
            ],
            await ChangesAsync(before));
    }

    [Fact]
    public async Task Attachments_write_rows_when_uploaded_and_deleted()
    {
        var system = await CreateSystemAsync();
        var before = await LastSequenceAsync();
        var storage = Options.Create(new StorageOptions { AttachmentsPath = _attachments });

        AttachmentDetails attachment;
        await using (var db = Context())
        {
            var uploaded = await Attachments(db, storage).UploadAsync(system.Id, "notes.txt", new MemoryStream("Harbor HR notes"u8.ToArray()));
            Assert.True(uploaded.IsOk, Describe(uploaded));
            attachment = uploaded.Value;
        }

        await using (var db = Context())
        {
            Assert.True((await Attachments(db, storage).DeleteAsync(attachment.Id)).IsOk);
        }

        Assert.Equal(
            [
                (SearchEntityKind.Attachment, attachment.Id, system.Id, SearchChangeKind.Created),
                (SearchEntityKind.Attachment, attachment.Id, system.Id, SearchChangeKind.Deleted),
            ],
            await ChangesAsync(before));
    }

    [Fact]
    public async Task A_change_rolled_back_takes_its_row_with_it()
    {
        var system = await CreateSystemAsync();
        var before = await LastSequenceAsync();

        await using (var db = Context())
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            var stored = await db.Records.SingleAsync(r => r.Id == system.Id);
            stored.Name = "Harbor HR Cloud";
            await db.SaveChangesAsync();
            Assert.Single(await db.SearchChanges.Where(c => c.Sequence > before).ToListAsync());
            await transaction.RollbackAsync();
        }

        Assert.Empty(await ChangesAsync(before));
    }

    [Fact]
    public async Task A_save_tried_again_after_a_failure_writes_one_row()
    {
        var system = await CreateSystemAsync();
        var before = await LastSequenceAsync();

        await using (var db = Context(new FailFirstSave()))
        {
            var stored = await db.Records.SingleAsync(r => r.Id == system.Id);
            stored.Name = "Harbor HR Cloud";
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            await db.SaveChangesAsync();
        }

        Assert.Equal([(SearchEntityKind.Record, system.Id, system.Id, SearchChangeKind.Updated)], await ChangesAsync(before));
    }

    [Fact]
    public async Task A_knowledge_entry_saved_again_after_the_database_refused_its_number_writes_one_row()
    {
        var system = await CreateSystemAsync();
        await using (var db = Database.CreateContext())
        {
            // The counter is behind the stored numbers (hand-edited data), so the first save collides on KB-0001 and is tried again.
            db.Counters.Add(new CounterEntity { Name = KnowledgeEntryService.CounterName, Value = 0 });
            db.KnowledgeEntries.Add(new KnowledgeEntryEntity
            {
                RecordId = system.Id,
                Number = 1,
                Title = "Taken",
                Solution = "<p>Already here.</p>",
                CreatedAt = TestData.Now,
                CreatedBy = "Test",
                UpdatedAt = TestData.Now,
                UpdatedBy = "Test",
            });
            await db.SaveChangesAsync();
        }

        var before = await LastSequenceAsync();
        KnowledgeEntryDetails entry;
        await using (var db = Context())
        {
            entry = (await new KnowledgeEntryService(db, Registry, Clock, User).CreateAsync(system.Id, new() { Title = "Export fails", Solution = "<p>Restart it.</p>" })).Value!;
        }

        Assert.Equal(2, entry.Number);
        Assert.Equal([(SearchEntityKind.KnowledgeEntry, entry.Id, system.Id, SearchChangeKind.Created)], await ChangesAsync(before));
    }

    [Fact]
    public async Task Text_for_an_attachment_that_is_not_loaded_is_refused()
    {
        var system = await CreateSystemAsync();
        await using var db = Context();
        var attachment = new AttachmentEntity
        {
            RecordId = system.Id,
            FileName = "notes.txt",
            ContentType = "text/plain",
            SizeBytes = 1,
            Sha256 = new string('0', 64),
            StoragePath = "x",
            UploadedAt = TestData.Now,
            UploadedBy = "Test",
        };
        db.Attachments.Add(attachment);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        db.AttachmentText.Add(new AttachmentTextEntity { AttachmentId = attachment.Id, Page = 1, Text = "Harbor", Status = ExtractionStatus.Extracted, ExtractedAt = TestData.Now });

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        Assert.Contains("must be loaded before its text is saved", refused.Message, StringComparison.Ordinal);
    }

    private AttachmentService Attachments(VitalsDbContext db, IOptions<StorageOptions> storage) =>
        new(db, new DiskAttachmentStore(storage), storage, TextExtractor, Clock, User, NullLogger<AttachmentService>.Instance);
}
