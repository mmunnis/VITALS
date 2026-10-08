using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Export;
using Vitals.Data.Entities;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Model;

/// <summary>
/// The tables that let several servers share one database (the multi-server spec, 3 and 4): files in chunks, the bulk
/// export line and its files, and the data-protection keys.
/// </summary>
public sealed class MultiServerModelTests : IDisposable
{
    private readonly TestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task A_files_chunks_are_kept_whole_and_each_place_holds_one()
    {
        var file = Guid.CreateVersion7();
        var big = new byte[4 * 1024 * 1024];
        Random.Shared.NextBytes(big);
        await using (var db = _database.CreateContext())
        {
            db.AttachmentChunks.AddRange(new AttachmentChunkEntity { FileId = file, ChunkIndex = 0, Data = big }, new AttachmentChunkEntity { FileId = file, ChunkIndex = 1, Data = [1, 2, 3] });
            await db.SaveChangesAsync();
        }

        await using (var db = _database.CreateContext())
        {
            db.AttachmentChunks.Add(new AttachmentChunkEntity { FileId = file, ChunkIndex = 1, Data = [4] });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        await using var read = _database.CreateContext();
        Assert.Equal(big, await read.AttachmentChunks.Where(c => c.FileId == file && c.ChunkIndex == 0).Select(c => c.Data).SingleAsync());
        Assert.Equal([big.LongLength, 3L], await read.AttachmentChunks.Where(c => c.FileId == file).OrderBy(c => c.ChunkIndex).Select(c => (long)c.Data.Length).ToListAsync());
    }

    [Fact]
    public async Task A_person_has_one_waiting_or_running_bulk_export_and_any_number_of_finished_ones()
    {
        var owner = Guid.CreateVersion7();
        await using (var db = _database.CreateContext())
        {
            db.BulkExportJobs.AddRange(Job(owner, 1, active: true), Job(owner, 2, active: false), Job(owner, 3, active: false), Job(Guid.CreateVersion7(), 4, active: true));
            await db.SaveChangesAsync();
        }

        await using (var db = _database.CreateContext())
        {
            db.BulkExportJobs.Add(Job(owner, 5, active: true));
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        await using var read = _database.CreateContext();
        var first = await read.BulkExportJobs.SingleAsync(j => j.Sequence == 1);
        Assert.Equal((4, ExportFormat.Pdf, BulkExportState.Waiting, "Zz Retired Kiosk"), (await read.BulkExportJobs.CountAsync(), first.Format, first.State, Assert.Single(first.NotExported)));
    }

    [Fact]
    public async Task A_bulk_exports_chunks_belong_to_one_attempt_of_its_job()
    {
        var job = Guid.CreateVersion7();
        await using (var db = _database.CreateContext())
        {
            db.BulkExportChunks.AddRange(
                new BulkExportChunkEntity { JobId = job, Attempt = 1, ChunkIndex = 0, Data = [1] },
                new BulkExportChunkEntity { JobId = job, Attempt = 2, ChunkIndex = 0, Data = [2] });
            await db.SaveChangesAsync();
        }

        await using (var db = _database.CreateContext())
        {
            db.BulkExportChunks.Add(new BulkExportChunkEntity { JobId = job, Attempt = 2, ChunkIndex = 0, Data = [3] });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        await using var read = _database.CreateContext();
        Assert.Equal([1, 2], await read.BulkExportChunks.Where(c => c.JobId == job).OrderBy(c => c.Attempt).Select(c => (int)c.Data[0]).ToListAsync());
    }

    [Fact]
    public async Task Data_protection_keys_are_kept_as_their_xml()
    {
        await using (var db = _database.CreateContext())
        {
            db.DataProtectionKeys.Add(new DataProtectionKey { FriendlyName = "key-1", Xml = "<key id=\"1\" />" });
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        Assert.Equal(("key-1", "<key id=\"1\" />"), await read.DataProtectionKeys.Select(k => ValueTuple.Create(k.FriendlyName, k.Xml)).SingleAsync());
    }

    private static BulkExportJobEntity Job(Guid owner, long sequence, bool active) => new()
    {
        Id = Guid.NewGuid(),
        Sequence = sequence,
        OwnerId = owner,
        OwnerName = "Ana Lima",
        ActiveOwnerId = active ? owner : null,
        Format = ExportFormat.Pdf,
        State = active ? BulkExportState.Waiting : BulkExportState.Removed,
        StartedAt = TestData.Now,
        NotExported = ["Zz Retired Kiosk"],
    };
}
