using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Vitals.Core.Search;
using Vitals.Data.Attachments;
using Vitals.Data.Entities;
using Vitals.Data.Search;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Search;

/// <summary>
/// Attachments' text for search (sub-project 4 spec 4a and 6): read at upload into the AttachmentText table, a row a
/// page or the reason it wasn't read; deleted with the file; and a one-off pass for files uploaded before.
/// </summary>
public sealed class AttachmentTextTests : RecordTestBase, IDisposable
{
    private readonly IOptions<StorageOptions> _storage = Options.Create(new StorageOptions
    {
        AttachmentsPath = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}"),
    });

    public void Dispose()
    {
        if (Directory.Exists(_storage.Value.AttachmentsPath))
        {
            Directory.Delete(_storage.Value.AttachmentsPath, recursive: true);
        }
    }

    private AttachmentService Attachments(VitalsDbContext db) =>
        new(db, new DatabaseAttachmentStore(db), _storage, TextExtractor, Clock, User, NullLogger<AttachmentService>.Instance);

    private AttachmentTextPass Pass(VitalsDbContext db) =>
        new(db, new DatabaseAttachmentStore(db), TextExtractor, Clock, NullLogger<AttachmentTextPass>.Instance);

    private async Task<AttachmentDetails> UploadAsync(Guid recordId, string fileName, byte[] content)
    {
        await using var db = Context();
        var result = await Attachments(db).UploadAsync(recordId, fileName, new MemoryStream(content));
        Assert.True(result.IsOk, Describe(result));
        return result.Value;
    }

    private async Task<List<(int Page, string? Name, string? Text, ExtractionStatus Status, string? Reason)>> TextOfAsync(Guid attachmentId)
    {
        await using var db = Database.CreateContext();
        var rows = await db.AttachmentText.AsNoTracking().Where(t => t.AttachmentId == attachmentId).OrderBy(t => t.Page).ToListAsync();
        Assert.All(rows, r => Assert.Equal(TestData.Now, r.ExtractedAt));
        return [.. rows.Select(r => (r.Page, r.Name, r.Text, r.Status, r.Reason))];
    }

    [Fact]
    public async Task An_uploaded_files_text_is_stored_with_it()
    {
        var system = await CreateSystemAsync();

        var attachment = await UploadAsync(system.Id, "notes.txt", "Harbor HR notes\nRestart the payroll export.\n"u8.ToArray());

        Assert.Equal([(1, null, "Harbor HR notes\nRestart the payroll export.", ExtractionStatus.Extracted, null)], await TextOfAsync(attachment.Id));
    }

    [Fact]
    public async Task A_file_whose_text_is_not_read_is_kept_with_the_reason()
    {
        var system = await CreateSystemAsync();
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13];

        var attachment = await UploadAsync(system.Id, "diagram.png", png);

        Assert.Equal(
            [(0, null, null, ExtractionStatus.NotRead, "Pictures aren't read for search (there is no OCR); only the file name is searchable.")],
            await TextOfAsync(attachment.Id));
    }

    [Fact]
    public async Task A_file_whose_text_cannot_be_read_is_still_kept()
    {
        var system = await CreateSystemAsync();

        var attachment = await UploadAsync(system.Id, "contract.pdf", "%PDF-1.7 not really a PDF"u8.ToArray());

        Assert.Equal(
            [(0, null, null, ExtractionStatus.Failed, "The file couldn't be read (it may be damaged), so only its name is searchable.")],
            await TextOfAsync(attachment.Id));
    }

    [Fact]
    public async Task Deleting_an_attachment_deletes_its_text()
    {
        var system = await CreateSystemAsync();
        var attachment = await UploadAsync(system.Id, "notes.txt", "Harbor HR notes"u8.ToArray());

        await using (var db = Context())
        {
            Assert.True((await Attachments(db).DeleteAsync(attachment.Id)).IsOk);
        }

        Assert.Empty(await TextOfAsync(attachment.Id));
    }

    [Fact]
    public async Task The_pass_reads_the_text_of_files_uploaded_before_search_and_then_finds_nothing_to_do()
    {
        var system = await CreateSystemAsync();
        var first = await AddWithoutTextAsync(system.Id, "notes.txt", "Harbor HR notes"u8.ToArray());
        var second = await AddWithoutTextAsync(system.Id, "hosts.csv", "host,ip\nhrapp01,10.20.30.41"u8.ToArray());
        long before;
        await using (var db = Database.CreateContext())
        {
            before = await db.SearchChanges.MaxAsync(c => c.Sequence);
        }

        await using (var db = Context())
        {
            Assert.Equal(2, await Pass(db).RunAsync());
            Assert.Equal(0, await Pass(db).RunAsync());
        }

        Assert.Equal([(1, null, "Harbor HR notes", ExtractionStatus.Extracted, null)], await TextOfAsync(first));
        Assert.Equal([(1, null, "host,ip\nhrapp01,10.20.30.41", ExtractionStatus.Extracted, null)], await TextOfAsync(second));
        // Each file: its claim, then its text.
        await using var read = Database.CreateContext();
        Assert.Equal(
            [
                (first, system.Id, SearchChangeKind.Updated), (first, system.Id, SearchChangeKind.Updated),
                (second, system.Id, SearchChangeKind.Updated), (second, system.Id, SearchChangeKind.Updated),
            ],
            (await read.SearchChanges.Where(c => c.Sequence > before).OrderBy(c => c.Sequence).ToListAsync()).Select(c => (c.EntityId, c.RecordId, c.Change)));
    }

    [Fact]
    public async Task The_pass_records_a_file_missing_from_storage_once_files_have_moved_into_the_database()
    {
        var system = await CreateSystemAsync();
        var missing = await AddWithoutTextAsync(system.Id, "notes.txt", content: null);

        // Until the move from disk has finished, the file may be on another server's disk: it waits for a later start.
        await using (var db = Context())
        {
            Assert.Equal(0, await Pass(db).RunAsync());
        }

        Assert.Empty(await TextOfAsync(missing));
        await using (var db = Context())
        {
            db.Counters.Add(new CounterEntity { Name = AttachmentMove.FinishedCounter, Value = 0 });
            await db.SaveChangesAsync();
            Assert.Equal(1, await Pass(db).RunAsync());
        }

        Assert.Equal([(0, null, null, ExtractionStatus.Failed, AttachmentTextPass.MissingFileReason)], await TextOfAsync(missing));
    }

    [Fact]
    public async Task The_pass_leaves_a_file_another_server_claimed_first_and_carries_on()
    {
        var system = await CreateSystemAsync();
        var taken = await AddWithoutTextAsync(system.Id, "notes.txt", "Harbor HR notes"u8.ToArray());
        var next = await AddWithoutTextAsync(system.Id, "hosts.csv", "host,ip"u8.ToArray());
        var rival = new BeforeEachSave(async () =>
        {
            await using var other = Database.CreateContext();
            if (!await other.AttachmentText.AnyAsync(t => t.AttachmentId == taken))
            {
                other.AttachmentText.Add(new AttachmentTextEntity { AttachmentId = taken, Page = 0, Status = ExtractionStatus.Failed, Reason = AttachmentTextPass.UnfinishedReason, ExtractedAt = TestData.Now });
                await other.SaveChangesAsync();
            }
        });

        await using (var db = Context(rival))
        {
            Assert.Equal(1, await Pass(db).RunAsync());
        }

        Assert.Equal([(0, null, null, ExtractionStatus.Failed, AttachmentTextPass.UnfinishedReason)], await TextOfAsync(taken));
        Assert.Equal([(1, null, "host,ip", ExtractionStatus.Extracted, null)], await TextOfAsync(next));
    }

    [Fact]
    public async Task A_file_whose_reading_never_finished_is_not_read_again()
    {
        var system = await CreateSystemAsync();
        var stuck = await AddWithoutTextAsync(system.Id, "notes.txt", "Harbor HR notes"u8.ToArray());
        await using (var db = Database.CreateContext())
        {
            db.AttachmentText.Add(new AttachmentTextEntity { AttachmentId = stuck, Page = 0, Status = ExtractionStatus.Failed, Reason = AttachmentTextPass.UnfinishedReason, ExtractedAt = TestData.Now });
            await db.SaveChangesAsync();
        }

        await using (var db = Context())
        {
            Assert.Equal(0, await Pass(db).RunAsync());
        }

        Assert.Equal([(0, null, null, ExtractionStatus.Failed, AttachmentTextPass.UnfinishedReason)], await TextOfAsync(stuck));
    }

    [Fact]
    public async Task A_file_left_busy_at_upload_is_read_by_the_next_pass()
    {
        var system = await CreateSystemAsync();
        var busy = await AddWithoutTextAsync(system.Id, "notes.txt", "Harbor HR notes"u8.ToArray());
        await using (var db = Database.CreateContext())
        {
            db.AttachmentText.Add(new AttachmentTextEntity { AttachmentId = busy, Page = 0, Status = ExtractionStatus.Busy, Reason = "Busy", ExtractedAt = TestData.Now });
            await db.SaveChangesAsync();
        }

        await using (var db = Context())
        {
            Assert.Equal(1, await Pass(db).RunAsync());
        }

        Assert.Equal([(1, null, "Harbor HR notes", ExtractionStatus.Extracted, null)], await TextOfAsync(busy));
    }

    [Fact]
    public async Task Stopping_while_a_file_is_read_gives_its_claim_back()
    {
        var system = await CreateSystemAsync();
        var file = await AddWithoutTextAsync(system.Id, "notes.txt", "Harbor HR notes"u8.ToArray());
        using var stopping = new CancellationTokenSource();

        await using (var db = Context())
        {
            var pass = new AttachmentTextPass(db, new DatabaseAttachmentStore(db), new StopsVitals(stopping), Clock, NullLogger<AttachmentTextPass>.Instance);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pass.RunAsync(stopping.Token));
        }

        Assert.Empty(await TextOfAsync(file));
    }

    /// <summary>An extractor during which VITALS is told to stop.</summary>
    private sealed class StopsVitals(CancellationTokenSource stopping) : IAttachmentTextExtractor
    {
        public Task<ExtractedText> ExtractAsync(string extension, Stream content, CancellationToken cancellationToken = default)
        {
            stopping.Cancel();
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(ExtractedText.NotRead("never"));
        }
    }

    /// <summary>An attachment as one uploaded before search existed: its file stored, its row saved, no text.</summary>
    private async Task<Guid> AddWithoutTextAsync(Guid recordId, string fileName, byte[]? content)
    {
        await using var db = Context();
        var stored = content is null ? null : await new DatabaseAttachmentStore(db).SaveAsync(new MemoryStream(content), _storage.Value.MaxAttachmentBytes, CancellationToken.None);
        var attachment = new AttachmentEntity
        {
            RecordId = recordId,
            FileName = fileName,
            ContentType = "text/plain",
            SizeBytes = content?.Length ?? 1,
            Sha256 = stored?.Sha256 ?? new string('0', 64),
            StoragePath = stored?.StoragePath ?? Guid.CreateVersion7().ToString("N"),
            UploadedAt = TestData.Now.AddDays(-30),
            UploadedBy = "Test",
        };
        db.Attachments.Add(attachment);
        await db.SaveChangesAsync();
        return attachment.Id;
    }
}
