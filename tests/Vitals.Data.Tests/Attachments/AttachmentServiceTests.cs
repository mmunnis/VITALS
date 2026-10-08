using System.Text;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Vitals.Core.Fields;
using Vitals.Data.Attachments;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Attachments;

public sealed class AttachmentServiceTests : RecordTestBase, IDisposable
{
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52];

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");

    private StorageOptions Storage { get; } = new();

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private AttachmentService Attachments(VitalsDbContext db)
    {
        Storage.AttachmentsPath = _root;
        return new(db, new DatabaseAttachmentStore(db), Options.Create(Storage), TextExtractor, Clock, User, NullLogger<AttachmentService>.Instance);
    }

    private async Task<OperationResult<AttachmentDetails>> UploadAsync(Guid recordId, string? fileName, byte[] content)
    {
        await using var db = Context();
        return await Attachments(db).UploadAsync(recordId, fileName, new MemoryStream(content));
    }

    private async Task<AttachmentDetails> UploadPngAsync(Guid recordId, string fileName = "harbor-architecture.png")
    {
        var result = await UploadAsync(recordId, fileName, PngBytes);
        Assert.True(result.IsOk, Describe(result));
        return result.Value;
    }

    /// <summary>The names of the stored files (a file's chunks share its name).</summary>
    private string[] StoredFiles()
    {
        using var db = Database.CreateContext();
        return [.. db.AttachmentChunks.Select(c => c.FileId).Distinct().AsEnumerable().Select(id => id.ToString("N"))];
    }

    private byte[] StoredBytes(string name)
    {
        using var db = Database.CreateContext();
        return [.. db.AttachmentChunks.Where(c => c.FileId == Guid.ParseExact(name, "N")).OrderBy(c => c.ChunkIndex).AsEnumerable().SelectMany(c => c.Data)];
    }

    private void DeleteStored(string name)
    {
        using var db = Database.CreateContext();
        db.AttachmentChunks.Where(c => c.FileId == Guid.ParseExact(name, "N")).ExecuteDelete();
    }

    [Fact]
    public async Task An_upload_is_kept_with_its_checked_type_size_and_hash()
    {
        var system = await CreateSystemAsync();

        var attachment = await UploadPngAsync(system.Id, @"C:\Users\mmunnis\harbor-architecture.png");

        Assert.Equal(
            (system.Id, "harbor-architecture.png", "image/png", 16L, true, TestData.Now, "Michael Munnis"),
            (attachment.RecordId, attachment.FileName, attachment.ContentType, attachment.SizeBytes, attachment.Inline, attachment.UploadedAt, attachment.UploadedBy));
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(PngBytes)), attachment.Sha256);
        var file = Assert.Single(StoredFiles());
        Assert.Equal(PngBytes, StoredBytes(file));
        Assert.DoesNotContain("harbor", file, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Uploading_and_deleting_never_touch_the_record_and_are_audited()
    {
        var system = await CreateSystemAsync();
        Clock.Advance(TimeSpan.FromHours(1));

        var attachment = await UploadPngAsync(system.Id);
        await using (var db = Context())
        {
            Assert.True((await Attachments(db).DeleteAsync(attachment.Id)).IsOk);
        }

        await using var read = Database.CreateContext();
        var record = await read.Records.SingleAsync(r => r.Id == system.Id);
        Assert.Equal((system.ConcurrencyStamp, system.UpdatedAt), (record.ConcurrencyStamp, record.UpdatedAt));
        var events = (await AuditEventsAsync()).Where(e => e.EntityType == "Attachment").ToList();
        Assert.Equal([AuditAction.Create, AuditAction.Delete], events.Select(e => e.Action).Order());
        Assert.All(events, e => Assert.Equal((attachment.Id.ToString(), system.Id), (e.EntityId, e.RecordId)));
        Assert.All(events, e => Assert.DoesNotContain("storagePath", e.Changes, StringComparison.Ordinal));
        Assert.Empty(StoredFiles());
    }

    [Fact]
    public async Task An_attachments_row_its_text_and_its_file_are_deleted_in_one_transaction()
    {
        var system = await CreateSystemAsync();
        var attachment = await UploadPngAsync(system.Id);
        await using (var db = Context())
        {
            var service = new AttachmentService(db, new FlakyStore(new DatabaseAttachmentStore(db)) { FailToDelete = true }, Options.Create(Storage), TextExtractor, Clock, User, NullLogger<AttachmentService>.Instance);

            await Assert.ThrowsAsync<IOException>(() => service.DeleteAsync(attachment.Id));
        }

        await using var read = Context();
        Assert.Equal(attachment.Id, Assert.Single((await Attachments(read).ListAsync(system.Id)).Value!).Id);
        Assert.NotEmpty(await read.AttachmentText.Where(t => t.AttachmentId == attachment.Id).ToListAsync());
        Assert.Single(StoredFiles());
    }

    [Fact]
    public async Task The_audit_events_never_contain_the_generated_name_of_the_stored_file()
    {
        var system = await CreateSystemAsync();
        var attachment = await UploadPngAsync(system.Id);
        var storedName = Assert.Single(StoredFiles());
        await using (var db = Context())
        {
            Assert.True((await Attachments(db).DeleteAsync(attachment.Id)).IsOk);
        }

        var events = (await AuditEventsAsync()).Where(e => e.EntityType == "Attachment").ToList();

        Assert.Equal(2, events.Count);
        Assert.All(events, e => Assert.DoesNotContain(storedName, e.Changes ?? string.Empty, StringComparison.OrdinalIgnoreCase));
        Assert.All(events, e => Assert.Contains("harbor-architecture.png", e.Changes ?? string.Empty, StringComparison.Ordinal));
    }

    public static readonly TheoryData<string?, byte[], string> Refused = new()
    {
        { "diagram.svg", "<svg onload=\"alert(1)\"/>"u8.ToArray(), ".svg files are not allowed. Allowed types: png, jpg, jpeg, gif, webp, pdf, docx, xlsx, pptx, txt, csv, vsdx, zip." },
        { "page.html", "<script>alert(1)</script>"u8.ToArray(), ".html files are not allowed. Allowed types: png, jpg, jpeg, gif, webp, pdf, docx, xlsx, pptx, txt, csv, vsdx, zip." },
        { "README", "notes"u8.ToArray(), "The file needs an extension. Allowed types: png, jpg, jpeg, gif, webp, pdf, docx, xlsx, pptx, txt, csv, vsdx, zip." },
        { "contract.pdf", PngBytes, "The file's content is not a .pdf file." },
        { "photo.png", "<html><script>alert(1)</script></html>"u8.ToArray(), "The file's content is not a .png file." },
        { "empty.txt", [], "The file is empty." },
        { "  ", PngBytes, "The file needs a name." },
        { null, PngBytes, "The file needs a name." },
    };

    [Theory]
    [MemberData(nameof(Refused))]
    public async Task A_file_that_is_not_allowed_or_not_what_it_claims_is_refused_and_nothing_is_kept(string? fileName, byte[] content, string message)
    {
        var system = await CreateSystemAsync();

        var result = await UploadAsync(system.Id, fileName, content);

        Assert.Equal(new FieldError("file", message), Assert.Single(result.Errors));
        Assert.Empty(StoredFiles());
        await using var db = Database.CreateContext();
        Assert.Empty(await db.Attachments.ToListAsync());
    }

    [Fact]
    public async Task A_check_that_fails_leaves_no_file_behind()
    {
        var system = await CreateSystemAsync();
        Storage.AttachmentsPath = _root;
        await using var db = Context();
        var service = new AttachmentService(db, new UnreadableStore(new DatabaseAttachmentStore(db)), Options.Create(Storage), TextExtractor, Clock, User, NullLogger<AttachmentService>.Instance);

        await Assert.ThrowsAsync<IOException>(() => service.UploadAsync(system.Id, "harbor-architecture.png", new MemoryStream(PngBytes)));

        Assert.Empty(StoredFiles());
    }

    [Fact]
    public async Task A_clean_up_that_fails_does_not_replace_the_error_that_caused_it_and_is_logged()
    {
        var system = await CreateSystemAsync();
        Storage.AttachmentsPath = _root;
        var log = new TestLogger<AttachmentService>();
        await using var db = Context();
        var store = new FlakyStore(new DatabaseAttachmentStore(db)) { FailToRead = true, FailToDelete = true };
        var service = new AttachmentService(db, store, Options.Create(Storage), TextExtractor, Clock, User, log);

        var error = await Assert.ThrowsAsync<IOException>(() => service.UploadAsync(system.Id, "harbor-architecture.png", new MemoryStream(PngBytes)));

        Assert.Equal("The disk went away.", error.Message);
        Assert.Single(log.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("could not be deleted", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_refusal_is_still_reported_when_the_refused_file_cannot_be_deleted()
    {
        var system = await CreateSystemAsync();
        Storage.AttachmentsPath = _root;
        var log = new TestLogger<AttachmentService>();
        await using var db = Context();
        var store = new FlakyStore(new DatabaseAttachmentStore(db)) { FailToDelete = true };
        var service = new AttachmentService(db, store, Options.Create(Storage), TextExtractor, Clock, User, log);

        var result = await service.UploadAsync(system.Id, "contract.pdf", new MemoryStream(PngBytes));

        Assert.Equal(new FieldError("file", "The file's content is not a .pdf file."), Assert.Single(result.Errors));
        Assert.Single(log.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("could not be deleted", StringComparison.Ordinal));
    }

    [Fact]
    public async Task An_upload_cancelled_while_the_file_is_being_written_leaves_no_file()
    {
        var system = await CreateSystemAsync();
        using var cancel = new CancellationTokenSource();
        await using var db = Context();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Attachments(db).UploadAsync(system.Id, "harbor-architecture.png", new CancellingStream(PngBytes, cancel), cancel.Token));

        Assert.Empty(StoredFiles());
        await using var read = Database.CreateContext();
        Assert.Empty(await read.Attachments.ToListAsync());
    }

    [Fact]
    public async Task An_upload_cancelled_after_the_file_was_stored_removes_it_again()
    {
        var system = await CreateSystemAsync();
        Storage.AttachmentsPath = _root;
        using var cancel = new CancellationTokenSource();
        await using var db = Context();
        var store = new FlakyStore(new DatabaseAttachmentStore(db)) { OnRead = cancel.Cancel };
        var service = new AttachmentService(db, store, Options.Create(Storage), TextExtractor, Clock, User, NullLogger<AttachmentService>.Instance);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.UploadAsync(system.Id, "harbor-architecture.png", new MemoryStream(PngBytes), cancel.Token));

        Assert.Empty(StoredFiles());
        await using var read = Database.CreateContext();
        Assert.Empty(await read.Attachments.ToListAsync());
    }

    [Fact]
    public async Task A_file_over_the_limit_is_refused()
    {
        var system = await CreateSystemAsync();
        Storage.MaxAttachmentBytes = 10;

        var result = await UploadAsync(system.Id, "harbor-architecture.png", PngBytes);

        Assert.Equal(new FieldError("file", "The file is larger than the limit of 10 bytes."), Assert.Single(result.Errors));
        Assert.Empty(StoredFiles());
    }

    [Fact]
    public async Task Configured_types_replace_the_default_list()
    {
        var system = await CreateSystemAsync();
        Storage.AllowedExtensions = ["pdf"];

        var result = await UploadAsync(system.Id, "harbor-architecture.png", PngBytes);

        Assert.Equal(new FieldError("file", ".png files are not allowed. Allowed types: pdf."), Assert.Single(result.Errors));
    }

    [Fact]
    public async Task Unknown_records_and_archived_records_are_refused_but_archived_attachments_stay_readable()
    {
        var system = await CreateSystemAsync();
        var attachment = await UploadPngAsync(system.Id);
        await using (var db = Context())
        {
            Assert.True((await Records(db).ArchiveAsync(system.Id)).IsOk);
        }

        var unknown = await UploadAsync(Guid.NewGuid(), "harbor-architecture.png", PngBytes);
        var archived = await UploadAsync(system.Id, "harbor-architecture.png", PngBytes);
        await using var other = Context();
        var deleted = await Attachments(other).DeleteAsync(attachment.Id);

        Assert.Equal((OperationStatus.NotFound, AttachmentService.RecordMissingMessage), (unknown.Status, unknown.Message));
        Assert.Equal((OperationStatus.Conflict, AttachmentService.ArchivedMessage), (archived.Status, archived.Message));
        Assert.Equal((OperationStatus.Conflict, AttachmentService.ArchivedMessage), (deleted.Status, deleted.Message));
        Assert.Single((await Attachments(other).ListAsync(system.Id)).Value!);
        await using var content = (await Attachments(other).OpenAsync(attachment.Id)).Value!.Content;
        Assert.Single(StoredFiles());
    }

    [Fact]
    public async Task A_records_attachments_are_listed_newest_first()
    {
        var system = await CreateSystemAsync();
        await UploadPngAsync(system.Id, "first.png");
        Clock.Advance(TimeSpan.FromMinutes(5));
        await UploadAsync(system.Id, "runbook.txt", "Restart the export."u8.ToArray());

        await using var db = Context();
        var list = (await Attachments(db).ListAsync(system.Id)).Value!;

        Assert.Equal(["runbook.txt", "first.png"], list.Select(a => a.FileName));
        Assert.Equal(("text/plain", false), (list[0].ContentType, list[0].Inline));
        Assert.Equal(AttachmentService.RecordMissingMessage, (await Attachments(db).ListAsync(Guid.NewGuid())).Message);
    }

    [Fact]
    public async Task An_attachment_opens_with_its_content_and_a_missing_file_is_reported()
    {
        var system = await CreateSystemAsync();
        var attachment = await UploadPngAsync(system.Id);
        await using var db = Context();

        var opened = (await Attachments(db).OpenAsync(attachment.Id)).Value!;
        using (var copy = new MemoryStream())
        {
            await using (opened.Content)
            {
                await opened.Content.CopyToAsync(copy);
            }

            Assert.Equal(PngBytes, copy.ToArray());
            Assert.Equal(attachment, opened.Attachment);
        }

        DeleteStored(Assert.Single(StoredFiles()));
        Assert.Equal(AttachmentService.FileMissingMessage, (await Attachments(db).OpenAsync(attachment.Id)).Message);
        Assert.Equal(AttachmentService.AttachmentMissingMessage, (await Attachments(db).OpenAsync(Guid.NewGuid())).Message);
    }

    [Fact]
    public async Task An_attachment_the_record_still_uses_cannot_be_deleted()
    {
        var system = await CreateSystemAsync();
        var diagram = await UploadPngAsync(system.Id, "diagram.png");
        var photo = await UploadPngAsync(system.Id, "rack.png");
        await using (var db = Context())
        {
            var edit = Edit(system) with
            {
                Document = new()
                {
                    Values = Doc($$$"""{"diagrams":{"attachmentIds":["{{{diagram.Id}}}"]},"notes":"<p><img src=\"attachment:{{{photo.Id}}}\"></p>"}""").Values,
                    ExtraFields =
                    [
                        new FieldDefinition { Key = "diagrams", Section = "overview", Label = "Diagrams", Type = "attachment" },
                        new FieldDefinition { Key = "notes", Section = "overview", Label = "Notes", Type = "richText" },
                    ],
                },
            };
            var saved = await Records(db).UpdateAsync(system.Id, edit);
            Assert.True(saved.IsOk, Describe(saved));
        }

        await using var other = Context();
        Assert.All(
            [await Attachments(other).DeleteAsync(diagram.Id), await Attachments(other).DeleteAsync(photo.Id)],
            r => Assert.Equal((OperationStatus.Conflict, AttachmentService.InUseMessage), (r.Status, r.Message)));
        Assert.Equal(2, StoredFiles().Length);
    }

    [Fact]
    public async Task An_attachment_used_in_a_list_or_named_in_a_table_cell_cannot_be_deleted_but_an_unused_one_can()
    {
        var system = await CreateSystemAsync();
        var scan = await UploadPngAsync(system.Id, "scan.png");
        var cell = await UploadPngAsync(system.Id, "cell.png");
        var unused = await UploadPngAsync(system.Id, "unused.png");
        await using (var db = Context())
        {
            var edit = Edit(system) with
            {
                Document = new()
                {
                    Values = Doc($$$"""
                        {
                          "scans":[{"attachmentIds":["{{{scan.Id}}}"]}],
                          "ports":[{"label":"Diagram: attachment:{{{cell.Id}}}"}]
                        }
                        """).Values,
                    ExtraFields =
                    [
                        new FieldDefinition { Key = "scans", Section = "overview", Label = "Scans", Type = "list", Settings = Settings("""{"itemType":"attachment"}""") },
                        new FieldDefinition { Key = "ports", Section = "overview", Label = "Ports", Type = "table", Settings = Settings("""{"columns":[{"key":"label","label":"Label","type":"text"}]}""") },
                    ],
                },
            };
            var saved = await Records(db).UpdateAsync(system.Id, edit);
            Assert.True(saved.IsOk, Describe(saved));
        }

        await using var other = Context();
        Assert.Equal(OperationStatus.Conflict, (await Attachments(other).DeleteAsync(scan.Id)).Status);
        Assert.Equal(OperationStatus.Conflict, (await Attachments(other).DeleteAsync(cell.Id)).Status);
        Assert.True((await Attachments(other).DeleteAsync(unused.Id)).IsOk);
        Assert.Equal(2, StoredFiles().Length);
        Assert.Equal(["cell.png", "scan.png"], (await Attachments(other).ListAsync(system.Id)).Value!.Select(a => a.FileName).Order());
    }

    [Fact]
    public async Task A_record_can_only_use_its_own_attachments()
    {
        var harbor = await CreateSystemAsync();
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));
        var contract = await UploadPngAsync(erp.Id, "erp-contract.png");
        await using var db = Context();

        var edit = Edit(harbor) with
        {
            Document = new()
            {
                Values = Doc($$$"""{"diagrams":{"attachmentIds":["{{{contract.Id}}}"]}}""").Values,
                ExtraFields = [new FieldDefinition { Key = "diagrams", Section = "overview", Label = "Diagrams", Type = "attachment" }],
            },
        };
        var result = await Records(db).UpdateAsync(harbor.Id, edit);

        Assert.Equal(new FieldError("values.diagrams.attachmentIds[0]", "This attachment does not belong to this record."), Assert.Single(result.Errors));
    }

    private static JsonObject Settings(string json) => JsonNode.Parse(json)!.AsObject();

    /// <summary>Gives the bytes of a file, then cancels the upload and refuses to read more, like a client that gives up.</summary>
    private sealed class CancellingStream(byte[] content, CancellationTokenSource cancel) : MemoryStream(content)
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var read = await base.ReadAsync(buffer, cancellationToken);
            if (read > 0)
            {
                await cancel.CancelAsync();
                return read;
            }

            cancellationToken.ThrowIfCancellationRequested();
            return read;
        }
    }

    /// <summary>A store that can fail to read back what it stored, or to delete it.</summary>
    private sealed class FlakyStore(IAttachmentStore inner) : IAttachmentStore
    {
        public bool FailToRead { get; init; }

        public bool FailToDelete { get; init; }

        public Action? OnRead { get; init; }

        public Task<StoredFile?> SaveAsync(Stream content, long maxBytes, CancellationToken cancellationToken = default) => inner.SaveAsync(content, maxBytes, cancellationToken);

        public Task<Stream?> OpenReadAsync(string storagePath, CancellationToken cancellationToken = default)
        {
            OnRead?.Invoke();
            return FailToRead ? throw new IOException("The disk went away.") : inner.OpenReadAsync(storagePath, cancellationToken);
        }

        public Task DeleteAsync(string storagePath, CancellationToken cancellationToken = default) =>
            FailToDelete ? throw new IOException("The file is locked.") : inner.DeleteAsync(storagePath, cancellationToken);

        public Task<IReadOnlySet<string>> WhichExistAsync(IReadOnlyCollection<string> storagePaths, CancellationToken cancellationToken = default) =>
            inner.WhichExistAsync(storagePaths, cancellationToken);
    }

    /// <summary>Stores files, but cannot read them back, like storage that fails after the write.</summary>
    private sealed class UnreadableStore(IAttachmentStore inner) : IAttachmentStore
    {
        public Task<StoredFile?> SaveAsync(Stream content, long maxBytes, CancellationToken cancellationToken = default) => inner.SaveAsync(content, maxBytes, cancellationToken);

        public Task<Stream?> OpenReadAsync(string storagePath, CancellationToken cancellationToken = default) => throw new IOException("The disk went away.");

        public Task DeleteAsync(string storagePath, CancellationToken cancellationToken = default) => inner.DeleteAsync(storagePath, cancellationToken);

        public Task<IReadOnlySet<string>> WhichExistAsync(IReadOnlyCollection<string> storagePaths, CancellationToken cancellationToken = default) =>
            inner.WhichExistAsync(storagePaths, cancellationToken);
    }
}
