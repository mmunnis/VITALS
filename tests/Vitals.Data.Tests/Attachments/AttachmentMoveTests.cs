using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Vitals.Data.Attachments;
using Vitals.Data.Entities;
using Vitals.Data.Settings;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Attachments;

/// <summary>
/// The one-off move of the files kept on disk into the database (the multi-server spec, 3.2 and 6): moved and checked,
/// a missing or changed file left alone, never twice, one server at a time.
/// </summary>
public sealed class AttachmentMoveTests : RecordTestBase, IDisposable
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52];

    private readonly StorageOptions _storage = new() { AttachmentsPath = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}") };
    private readonly TestLogger<AttachmentMove> _log = new();

    public void Dispose()
    {
        if (Directory.Exists(_storage.AttachmentsPath))
        {
            Directory.Delete(_storage.AttachmentsPath, recursive: true);
        }
    }

    private DiskAttachmentStore Disk => new(Options.Create(_storage));

    private AttachmentMove Move(VitalsDbContext db, StorageOptions? storage = null) => new(
        db,
        new DatabaseAttachmentStore(db),
        new DiskAttachmentStore(Options.Create(storage ?? _storage)),
        new ExportThemeService(db, new DatabaseAttachmentStore(db), Clock, User, NullLogger<ExportThemeService>.Instance),
        Options.Create(storage ?? _storage),
        Clock,
        _log);

    private async Task<AttachmentMoveResult> RunAsync(StorageOptions? storage = null)
    {
        await using var db = Context();
        return await Move(db, storage).RunAsync();
    }

    /// <summary>An attachment as one uploaded before the move: its file on disk, its row recording <paramref name="recorded"/> (its own content unless given).</summary>
    private async Task<string> OnDiskAsync(Guid recordId, string fileName, byte[]? content, byte[]? recorded = null)
    {
        var stored = content is null ? null : await Disk.SaveAsync(new MemoryStream(content), 1_000_000);
        recorded ??= content ?? Png;
        await using var db = Context();
        db.Attachments.Add(new AttachmentEntity
        {
            RecordId = recordId,
            FileName = fileName,
            ContentType = "image/png",
            SizeBytes = recorded.Length,
            Sha256 = Convert.ToHexStringLower(SHA256.HashData(recorded)),
            StoragePath = stored?.StoragePath ?? Guid.CreateVersion7().ToString("N"),
            UploadedAt = TestData.Now.AddDays(-30),
            UploadedBy = "Test",
        });
        await db.SaveChangesAsync();
        return db.Attachments.Local.Single().StoragePath;
    }

    private async Task<byte[]?> ReadAsync(string storagePath, bool fromDiskToo = false)
    {
        await using var db = Context();
        await using var stream = await new DatabaseAttachmentStore(db, fromDiskToo ? Disk : null).OpenReadAsync(storagePath);
        if (stream is null)
        {
            return null;
        }

        using var copy = new MemoryStream();
        await stream.CopyToAsync(copy);
        return copy.ToArray();
    }

    private async Task<List<string>> ListAsync(Guid recordId)
    {
        await using var db = Context();
        var service = new AttachmentService(db, new DatabaseAttachmentStore(db, Disk), Options.Create(_storage), TextExtractor, Clock, User, NullLogger<AttachmentService>.Instance);
        return [.. (await service.ListAsync(recordId)).Value!.Select(a => $"{a.FileName} {a.Available}").Order(StringComparer.Ordinal)];
    }

    [Fact]
    public async Task Files_on_disk_move_into_the_database_checked_and_stay_on_disk()
    {
        var system = await CreateSystemAsync();
        var diagram = await OnDiskAsync(system.Id, "diagram.png", Png);
        var runbook = await OnDiskAsync(system.Id, "runbook.txt", "Restart the export."u8.ToArray());
        var logo = (await Disk.SaveAsync(new MemoryStream(Png), 1_000_000))!.StoragePath;
        await using (var db = Context())
        {
            db.AppSettings.Add(new AppSettingEntity
            {
                Key = ExportThemeService.ThemeKey,
                Value = new JsonObject { ["logo"] = new JsonObject { ["id"] = Guid.ParseExact(logo, "N"), ["fileName"] = "logo.png", ["contentType"] = "image/png", ["sizeBytes"] = Png.Length } }.ToJsonString(),
            });
            await db.SaveChangesAsync();
        }

        var result = await RunAsync();

        Assert.Equal(new AttachmentMoveResult(AttachmentMoveOutcome.Finished, 3, 0), result);
        Assert.Equal(Png, await ReadAsync(diagram));
        Assert.Equal("Restart the export."u8.ToArray(), await ReadAsync(runbook));
        Assert.Equal(Png, await ReadAsync(logo));
        Assert.Equal(3, Directory.GetFiles(_storage.AttachmentsPath).Length);
        await using var read = Context();
        Assert.True(await AttachmentMove.IsFinishedAsync(read));
        Assert.Contains(_log.Entries, e => e.Level == LogLevel.Warning && e.Message.StartsWith("Moved 3 attachment files from ", StringComparison.Ordinal) && e.Message.Contains("then it can be removed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_missing_or_changed_file_is_left_alone_and_shows_as_unavailable()
    {
        var system = await CreateSystemAsync();
        var changed = await OnDiskAsync(system.Id, "diagram.png", Png, recorded: [.. Png, 0]);
        var missing = await OnDiskAsync(system.Id, "runbook.png", content: null);
        var good = await OnDiskAsync(system.Id, "rack.png", Png);

        Assert.Equal(Png, await ReadAsync(changed, fromDiskToo: true));
        var result = await RunAsync();

        Assert.Equal(new AttachmentMoveResult(AttachmentMoveOutcome.Finished, 1, 2), result);
        Assert.Null(await ReadAsync(changed, fromDiskToo: true));
        Assert.Null(await ReadAsync(missing, fromDiskToo: true));
        Assert.Equal(Png, await ReadAsync(good));
        Assert.True(File.Exists(Path.Combine(_storage.AttachmentsPath, changed)));
        Assert.Single(_log.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("is not the file that was uploaded", StringComparison.Ordinal));
        Assert.Single(_log.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("is missing from", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_record_lists_a_file_that_could_not_be_moved_as_unavailable()
    {
        var system = await CreateSystemAsync();
        await OnDiskAsync(system.Id, "changed.png", Png, recorded: [.. Png, 0]);
        await OnDiskAsync(system.Id, "missing.png", content: null);
        await OnDiskAsync(system.Id, "good.png", Png);

        var before = await ListAsync(system.Id);
        await RunAsync();
        var after = await ListAsync(system.Id);

        Assert.Equal(["changed.png True", "good.png True", "missing.png False"], before);
        Assert.Equal(["changed.png False", "good.png True", "missing.png False"], after);
    }

    [Fact]
    public async Task Once_it_has_finished_it_never_runs_again()
    {
        var system = await CreateSystemAsync();
        await OnDiskAsync(system.Id, "diagram.png", Png);
        Assert.Equal(AttachmentMoveOutcome.Finished, (await RunAsync()).Outcome);
        var later = await OnDiskAsync(system.Id, "later.png", Png);

        var again = await RunAsync();

        Assert.Equal(new AttachmentMoveResult(AttachmentMoveOutcome.AlreadyDone, 0, 0), again);
        Assert.Null(await ReadAsync(later, fromDiskToo: true));
    }

    [Fact]
    public async Task One_server_moves_at_a_time_and_another_takes_over_once_its_lease_runs_out()
    {
        var system = await CreateSystemAsync();
        var diagram = await OnDiskAsync(system.Id, "diagram.png", Png);
        await using (var db = Context())
        {
            db.Counters.Add(new CounterEntity { Name = AttachmentMove.LeaseCounter, Value = (Clock.GetUtcNow() + TimeSpan.FromMinutes(4)).UtcTicks });
            await db.SaveChangesAsync();
        }

        Assert.Equal(new AttachmentMoveResult(AttachmentMoveOutcome.Busy, 0, 0), await RunAsync());
        Assert.Null(await ReadAsync(diagram));

        Clock.Advance(TimeSpan.FromMinutes(5));

        Assert.Equal(new AttachmentMoveResult(AttachmentMoveOutcome.Finished, 1, 0), await RunAsync());
        Assert.Equal(Png, await ReadAsync(diagram));
        await using var read = Context();
        Assert.Equal(0, (await read.Counters.SingleAsync(c => c.Name == AttachmentMove.LeaseCounter)).Value);
    }

    [Fact]
    public async Task Until_it_has_finished_a_file_not_moved_yet_is_read_from_disk()
    {
        var system = await CreateSystemAsync();
        var diagram = await OnDiskAsync(system.Id, "diagram.png", Png);

        Assert.Equal(Png, await ReadAsync(diagram, fromDiskToo: true));
        Assert.Null(await ReadAsync(diagram));
        await RunAsync();

        File.Delete(Path.Combine(_storage.AttachmentsPath, diagram));
        Assert.Equal(Png, await ReadAsync(diagram, fromDiskToo: true));
    }

    [Fact]
    public async Task A_server_without_the_folder_leaves_the_move_to_one_that_has_it()
    {
        var system = await CreateSystemAsync();
        var diagram = await OnDiskAsync(system.Id, "diagram.png", Png);
        var elsewhere = new StorageOptions { AttachmentsPath = _storage.AttachmentsPath + "-not-here" };

        Assert.Equal(new AttachmentMoveResult(AttachmentMoveOutcome.NotHere, 0, 1), await RunAsync(elsewhere));
        Directory.CreateDirectory(elsewhere.AttachmentsPath);
        Assert.Equal(AttachmentMoveOutcome.NotHere, (await RunAsync(elsewhere)).Outcome);
        Directory.Delete(elsewhere.AttachmentsPath);

        Assert.Equal(new AttachmentMoveResult(AttachmentMoveOutcome.Finished, 1, 0), await RunAsync());
        Assert.Equal(Png, await ReadAsync(diagram));
    }

    [Fact]
    public async Task With_nothing_to_move_it_finishes_on_any_server()
    {
        Assert.Equal(new AttachmentMoveResult(AttachmentMoveOutcome.Finished, 0, 0), await RunAsync());
        await using var db = Context();
        Assert.True(await AttachmentMove.IsFinishedAsync(db));
        Assert.DoesNotContain(_log.Entries, e => e.Level >= LogLevel.Warning);
    }
}
