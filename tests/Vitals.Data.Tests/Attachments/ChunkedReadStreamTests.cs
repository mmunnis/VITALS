using Vitals.Data.Attachments;

namespace Vitals.Data.Tests.Attachments;

/// <summary>Reading a file stored in chunks: one chunk at a time, only when the reader gets there.</summary>
public sealed class ChunkedReadStreamTests
{
    private static readonly byte[][] Chunks = [[0, 1, 2, 3], [4, 5, 6, 7], [8, 9]];

    private readonly List<int> _loaded = [];

    private ChunkedReadStream Open(Func<int, byte[]?>? load = null)
    {
        load ??= index => Chunks[index];
        return new ChunkedReadStream(10, 4, index => { _loaded.Add(index); return load(index); }, (index, _) => { _loaded.Add(index); return Task.FromResult(load(index)); });
    }

    [Fact]
    public async Task It_reads_each_chunk_once_and_only_when_the_reader_gets_there()
    {
        await using var stream = Open();
        var buffer = new byte[3];

        Assert.Equal(3, await stream.ReadAsync(buffer));
        Assert.Equal([0], _loaded);
        Assert.Equal(1, await stream.ReadAsync(buffer));
        Assert.Equal([0], _loaded);

        using var rest = new MemoryStream();
        await stream.CopyToAsync(rest);

        Assert.Equal([4, 5, 6, 7, 8, 9], rest.ToArray());
        Assert.Equal([0, 1, 2], _loaded);
        Assert.Equal((10, 3), (stream.Length, stream.ChunksRead));
    }

    [Fact]
    public void It_seeks_from_the_start_the_current_place_and_the_end()
    {
        using var stream = Open();

        stream.Seek(-1, SeekOrigin.End);
        Assert.Equal(9, stream.ReadByte());
        stream.Position = 4;
        Assert.Equal(4, stream.ReadByte());
        stream.Seek(2, SeekOrigin.Current);
        Assert.Equal(7, stream.ReadByte());
        stream.Position = 12;
        Assert.Equal(-1, stream.ReadByte());
        Assert.Equal([2, 1], _loaded);
        Assert.Throws<IOException>(() => stream.Seek(-11, SeekOrigin.End));
        Assert.Throws<NotSupportedException>(() => stream.Write([1], 0, 1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_chunk_gone_or_of_the_wrong_size_is_an_error_not_an_early_end(bool gone)
    {
        using var stream = Open(index => index == 1 ? (gone ? null : [4, 5]) : Chunks[index]);
        stream.Position = 5;

        Assert.Throws<IOException>(() => stream.ReadByte());
    }
}
