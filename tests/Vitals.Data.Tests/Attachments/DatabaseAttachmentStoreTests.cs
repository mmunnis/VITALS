using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Vitals.Data.Attachments;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Attachments;

/// <summary>Files in the database, in 4 MB chunks (the multi-server spec, 3.2 and 6).</summary>
public sealed class DatabaseAttachmentStoreTests : IDisposable
{
    private const int Chunk = DatabaseAttachmentStore.ChunkBytes;

    private readonly TestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    private static byte[] Bytes(int length)
    {
        var bytes = new byte[length];
        Random.Shared.NextBytes(bytes);
        return bytes;
    }

    private async Task<List<long>> ChunkSizesAsync()
    {
        await using var db = _database.CreateContext();
        return await db.AttachmentChunks.OrderBy(c => c.FileId).ThenBy(c => c.ChunkIndex).Select(c => (long)c.Data.Length).ToListAsync();
    }

    [Theory]
    [InlineData(1, new long[] { 1 })]
    [InlineData(Chunk - 1, new long[] { Chunk - 1 })]
    [InlineData(Chunk, new long[] { Chunk })]
    [InlineData(Chunk + 1, new long[] { Chunk, 1 })]
    [InlineData((2 * Chunk) + 5, new long[] { Chunk, Chunk, 5 })]
    public async Task A_file_is_kept_in_4_MB_chunks_with_its_size_and_hash_and_reads_back_whole(int length, long[] chunks)
    {
        var content = Bytes(length);
        StoredFile stored;
        await using (var db = _database.CreateContext())
        {
            stored = (await new DatabaseAttachmentStore(db).SaveAsync(new MemoryStream(content), maxBytes: 3L * Chunk))!;
        }

        Assert.Matches("^[0-9a-f]{32}$", stored.StoragePath);
        Assert.Equal((length, Convert.ToHexStringLower(SHA256.HashData(content))), (stored.SizeBytes, stored.Sha256));
        Assert.Equal(chunks, await ChunkSizesAsync());
        await using (var db = _database.CreateContext())
        {
            await using var read = (await new DatabaseAttachmentStore(db).OpenReadAsync(stored.StoragePath))!;
            using var copy = new MemoryStream();
            await read.CopyToAsync(copy);
            Assert.Equal(length, read.Length);
            Assert.Equal(content, copy.ToArray());
        }
    }

    [Fact]
    public async Task An_empty_file_is_one_empty_chunk_and_reads_as_empty()
    {
        await using var db = _database.CreateContext();
        var store = new DatabaseAttachmentStore(db);

        var stored = (await store.SaveAsync(new MemoryStream(), maxBytes: 10))!;

        Assert.Equal(0, stored.SizeBytes);
        Assert.Equal([0L], await ChunkSizesAsync());
        await using var read = (await store.OpenReadAsync(stored.StoragePath))!;
        Assert.Equal((0, -1), (read.Length, read.ReadByte()));
    }

    [Fact]
    public async Task A_file_over_the_limit_keeps_nothing_and_one_at_the_limit_is_kept()
    {
        await using var db = _database.CreateContext();
        var store = new DatabaseAttachmentStore(db);

        Assert.Null(await store.SaveAsync(new MemoryStream(Bytes(Chunk + 1)), maxBytes: Chunk));
        Assert.Empty(await ChunkSizesAsync());

        Assert.Equal(Chunk, (await store.SaveAsync(new MemoryStream(Bytes(Chunk)), maxBytes: Chunk))!.SizeBytes);
    }

    [Fact]
    public async Task A_failed_upload_leaves_nothing_behind()
    {
        await using var db = _database.CreateContext();

        var error = await Assert.ThrowsAsync<IOException>(() => new DatabaseAttachmentStore(db).SaveAsync(new BrokenStream(Chunk + 10), maxBytes: 3L * Chunk));

        Assert.Equal("The client went away.", error.Message);
        Assert.Empty(await ChunkSizesAsync());
    }

    [Fact]
    public async Task Inside_the_callers_transaction_a_file_is_kept_or_dropped_with_it()
    {
        await using var db = _database.CreateContext();
        var store = new DatabaseAttachmentStore(db);
        var kept = (await store.SaveAsync(new MemoryStream(Bytes(10)), maxBytes: 100))!;

        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            await store.SaveAsync(new MemoryStream(Bytes(10)), maxBytes: 100);
            await store.DeleteAsync(kept.StoragePath);
            Assert.Null(await store.OpenReadAsync(kept.StoragePath));
            await transaction.RollbackAsync();
        }

        Assert.Equal([10L], await ChunkSizesAsync());
        Assert.NotNull(await store.OpenReadAsync(kept.StoragePath));

        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            Assert.Null(await store.SaveAsync(new MemoryStream(Bytes(101)), maxBytes: 100));
            await transaction.CommitAsync();
        }

        Assert.Equal([10L], await ChunkSizesAsync());
    }

    [Fact]
    public async Task A_stored_file_seeks_and_deletes_and_a_missing_one_is_no_error()
    {
        var content = Bytes((2 * Chunk) + 100);
        await using var db = _database.CreateContext();
        var store = new DatabaseAttachmentStore(db);
        var stored = (await store.SaveAsync(new MemoryStream(content), maxBytes: 3L * Chunk))!;

        await using (var read = (await store.OpenReadAsync(stored.StoragePath))!)
        {
            read.Position = read.Length - 4;
            var tail = new byte[10];
            Assert.Equal(4, read.Read(tail));
            Assert.Equal(content[^4..], tail[..4]);
            read.Seek(Chunk - 2, SeekOrigin.Begin);
            Assert.Equal(4, await read.ReadAtLeastAsync(tail.AsMemory(0, 4), 4));
            Assert.Equal(content[(Chunk - 2)..(Chunk + 2)], tail[..4]);
        }

        await store.DeleteAsync(stored.StoragePath);
        await store.DeleteAsync(stored.StoragePath);

        Assert.Null(await store.OpenReadAsync(stored.StoragePath));
        Assert.Empty(await ChunkSizesAsync());
    }

    [Fact]
    public async Task A_file_whose_chunks_are_not_whole_is_not_read()
    {
        await using var db = _database.CreateContext();
        var store = new DatabaseAttachmentStore(db);
        var stored = (await store.SaveAsync(new MemoryStream(Bytes(Chunk + 10)), maxBytes: 3L * Chunk))!;

        await db.AttachmentChunks.Where(c => c.ChunkIndex == 0).ExecuteDeleteAsync();

        Assert.Null(await store.OpenReadAsync(stored.StoragePath));
    }

    [Fact]
    public async Task A_file_deleted_while_it_is_read_fails_rather_than_ending_early()
    {
        await using var db = _database.CreateContext();
        var store = new DatabaseAttachmentStore(db);
        var stored = (await store.SaveAsync(new MemoryStream(Bytes(Chunk + 10)), maxBytes: 3L * Chunk))!;
        await using var read = (await store.OpenReadAsync(stored.StoragePath))!;
        Assert.Equal(1, read.Read(new byte[1]));

        await store.DeleteAsync(stored.StoragePath);
        read.Position = Chunk;

        await Assert.ThrowsAsync<IOException>(async () => await read.ReadExactlyAsync(new byte[1]));
    }

    [Theory]
    [InlineData("../vitals.dev.db")]
    [InlineData("0199B1A0000070008000000000000001")]
    [InlineData("harbor-architecture.png")]
    [InlineData("0199b1a0000070008000000000000001\n")]
    public async Task Only_generated_names_are_read_or_deleted(string storagePath)
    {
        await using var db = _database.CreateContext();
        var store = new DatabaseAttachmentStore(db);

        await Assert.ThrowsAsync<ArgumentException>(() => store.OpenReadAsync(storagePath));
        await Assert.ThrowsAsync<ArgumentException>(() => store.DeleteAsync(storagePath));
    }

    /// <summary>Gives <paramref name="good"/> bytes, then fails, like a client that disconnects in the middle of an upload.</summary>
    private sealed class BrokenStream(int good) : Stream
    {
        private int _sent;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => _sent; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_sent >= good)
            {
                throw new IOException("The client went away.");
            }

            var n = Math.Min(count, good - _sent);
            buffer.AsSpan(offset, n).Fill(1);
            _sent += n;
            return n;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
