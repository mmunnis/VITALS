using System.Text;
using Microsoft.Extensions.Options;
using Vitals.Data.Attachments;

namespace Vitals.Data.Tests.Attachments;

public sealed class DiskAttachmentStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}", "attachments");
    private readonly DiskAttachmentStore _store;

    public DiskAttachmentStoreTests()
    {
        _store = new DiskAttachmentStore(Options.Create(new StorageOptions { AttachmentsPath = _root }));
    }

    public void Dispose()
    {
        var folder = Path.GetDirectoryName(_root)!;
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task A_file_is_saved_under_a_generated_name_with_its_size_and_hash()
    {
        var stored = (await _store.SaveAsync(new MemoryStream("hello"u8.ToArray()), maxBytes: 100))!;

        Assert.Matches("^[0-9a-f]{32}$", stored.StoragePath);
        Assert.Equal(5, stored.SizeBytes);
        Assert.Equal("2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824", stored.Sha256);
        Assert.Equal("hello", await File.ReadAllTextAsync(Path.Combine(_root, stored.StoragePath)));
    }

    [Fact]
    public async Task Content_over_the_limit_is_not_kept_and_content_at_the_limit_is()
    {
        Assert.Null(await _store.SaveAsync(new MemoryStream(new byte[101]), maxBytes: 100));
        Assert.Empty(Directory.GetFiles(_root));

        Assert.Equal(100, (await _store.SaveAsync(new MemoryStream(new byte[100]), maxBytes: 100))!.SizeBytes);
    }

    [Fact]
    public async Task A_failed_upload_leaves_nothing_behind()
    {
        await Assert.ThrowsAsync<IOException>(() => _store.SaveAsync(new BrokenStream(), maxBytes: 1_000_000));

        Assert.Empty(Directory.GetFiles(_root));
    }

    [Fact]
    public async Task A_stored_file_opens_and_deletes_and_a_missing_one_is_no_error()
    {
        var stored = (await _store.SaveAsync(new MemoryStream("diagram"u8.ToArray()), maxBytes: 100))!;

        await using (var read = _store.OpenRead(stored.StoragePath)!)
        {
            Assert.Equal("diagram", await new StreamReader(read, Encoding.UTF8).ReadToEndAsync());
        }

        _store.Delete(stored.StoragePath);
        _store.Delete(stored.StoragePath);
        Assert.Null(_store.OpenRead(stored.StoragePath));
        Assert.Null(new DiskAttachmentStore(Options.Create(new StorageOptions { AttachmentsPath = _root + "-missing" })).OpenRead(stored.StoragePath));
    }

    [Theory]
    [InlineData("../vitals.dev.db")]
    [InlineData("/etc/passwd")]
    [InlineData("0199B1A0000070008000000000000001")]
    [InlineData("harbor-architecture.png")]
    [InlineData("0199b1a0000070008000000000000001\n")]
    public void Only_generated_names_are_opened_or_deleted(string storagePath)
    {
        Assert.Throws<ArgumentException>(() => _store.OpenRead(storagePath));
        Assert.Throws<ArgumentException>(() => _store.Delete(storagePath));
    }

    /// <summary>Gives some bytes, then fails, like a client that disconnects in the middle of an upload.</summary>
    private sealed class BrokenStream : MemoryStream
    {
        private bool _sent;

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_sent)
            {
                throw new IOException("The client went away.");
            }

            _sent = true;
            buffer.Span[..10].Fill(1);
            return ValueTask.FromResult(10);
        }
    }
}
