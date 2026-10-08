namespace Vitals.Data.Attachments;

/// <summary>
/// A file stored in the database in chunks of the same size (all but the last), read one chunk at a time as the reader
/// moves through it, so reading a file never holds more than one chunk in memory. It can seek (uploads are checked by
/// their start and end) and knows its length. A chunk that isn't there any more, or isn't the size it should be,
/// is an <see cref="IOException"/>: the file was deleted or replaced while it was read.
/// </summary>
public sealed class ChunkedReadStream : Stream
{
    private readonly int _chunkSize;
    private readonly Func<int, byte[]?> _load;
    private readonly Func<int, CancellationToken, Task<byte[]?>> _loadAsync;
    private readonly long _length;
    private byte[]? _chunk;
    private int _chunkIndex = -1;
    private long _position;
    private bool _disposed;

    /// <param name="length">The file's length: the chunks' lengths added up.</param>
    /// <param name="chunkSize">The size of every chunk but the last.</param>
    /// <param name="load">Reads a chunk by its index (for <see cref="Read(Span{byte})"/>); null when it is gone.</param>
    /// <param name="loadAsync">The same, without blocking.</param>
    public ChunkedReadStream(long length, int chunkSize, Func<int, byte[]?> load, Func<int, CancellationToken, Task<byte[]?>> loadAsync)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(chunkSize);
        (_length, _chunkSize, _load, _loadAsync) = (length, chunkSize, load, loadAsync);
    }

    public override bool CanRead => !_disposed;

    public override bool CanSeek => !_disposed;

    public override bool CanWrite => false;

    public override long Length => _length;

    public override long Position
    {
        get => _position;
        set => Seek(value, SeekOrigin.Begin);
    }

    /// <summary>How many chunks have been read so far (a chunk read again after a seek counts again).</summary>
    public int ChunksRead { get; private set; }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (buffer.Length == 0 || _position >= _length)
        {
            return 0;
        }

        var index = (int)(_position / _chunkSize);
        if (index != _chunkIndex)
        {
            Use(index, _load(index));
        }

        return CopyTo(buffer);
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (buffer.Length == 0 || _position >= _length)
        {
            return 0;
        }

        var index = (int)(_position / _chunkSize);
        if (index != _chunkIndex)
        {
            Use(index, await _loadAsync(index, cancellationToken));
        }

        return CopyTo(buffer.Span);
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var target = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => _position + offset,
            SeekOrigin.End => _length + offset,
            _ => throw new ArgumentOutOfRangeException(nameof(origin)),
        };
        if (target < 0)
        {
            throw new IOException("A stored file can't be read before its start.");
        }

        _position = target;
        return target;
    }

    public override void Flush()
    {
    }

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        (_disposed, _chunk) = (true, null);
        base.Dispose(disposing);
    }

    private void Use(int index, byte[]? chunk)
    {
        var expected = Math.Min(_chunkSize, _length - ((long)index * _chunkSize));
        if (chunk is null || chunk.LongLength != expected)
        {
            throw new IOException($"Chunk {index} of a stored file is missing or not {expected} bytes: the file was deleted or replaced while it was read.");
        }

        (_chunk, _chunkIndex) = (chunk, index);
        ChunksRead++;
    }

    private int CopyTo(Span<byte> buffer)
    {
        var offset = (int)(_position - ((long)_chunkIndex * _chunkSize));
        var count = Math.Min(buffer.Length, _chunk!.Length - offset);
        _chunk.AsSpan(offset, count).CopyTo(buffer);
        _position += count;
        return count;
    }
}
