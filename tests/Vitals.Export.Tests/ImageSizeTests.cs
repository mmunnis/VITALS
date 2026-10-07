using System.Buffers.Binary;
using Vitals.Data.Seeding;

namespace Vitals.Export.Tests;

/// <summary>Picture sizes read from headers (sub-project 3 spec 5), and the pictures Word and PDF refuse to place.</summary>
public class ImageSizeTests
{
    private static byte[] Png(uint width, uint height, byte depth = 8)
    {
        var bytes = new byte[33];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R' }.CopyTo(bytes, 0);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(16), width);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(20), height);
        bytes[24] = depth;
        bytes[25] = 6;
        return bytes;
    }

    /// <summary>A JPEG's start, an APP0 segment, then a baseline frame header for 200 × 100.</summary>
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x04, 0x4A, 0x46, 0xFF, 0xC0, 0x00, 0x11, 0x08, 0x00, 0x64, 0x00, 0xC8, 0x03];

    private static readonly byte[] Gif = [.. "GIF89a"u8, 0x02, 0x00, 0x03, 0x00, 0x80, 0x00, 0x00];

    [Fact]
    public void Reads_the_size_of_a_png_a_jpeg_and_a_gif()
    {
        using var stream = SampleData.OpenArchitectureDiagram();
        using var copy = new MemoryStream();
        stream.CopyTo(copy);

        Assert.Equal(new ImageSize(720, 300), ImageSize.Read(copy.ToArray(), "image/png"));
        Assert.Equal(new ImageSize(200, 100), ImageSize.Read(Jpeg, "image/jpeg"));
        Assert.Equal(new ImageSize(2, 3), ImageSize.Read(Gif, "image/gif"));
    }

    [Fact]
    public void Bytes_that_are_not_the_type_they_claim_or_are_cut_short_have_no_size()
    {
        Assert.Null(ImageSize.Read(Gif, "image/png"));
        Assert.Null(ImageSize.Read(Png(10, 10), "image/jpeg"));
        Assert.Null(ImageSize.Read(Png(10, 10)[..20], "image/png"));
        Assert.Null(ImageSize.Read(Jpeg[..12], "image/jpeg"));
        Assert.Null(ImageSize.Read([0xFF, 0xD8, 0xFF, 0xDA, 0x00, 0x02], "image/jpeg"));
        Assert.Null(ImageSize.Read(Png(10, 10), "image/webp"));
        Assert.Null(ImageSize.Read(Png(10, 10), "image/svg+xml"));
    }

    [Fact]
    public void A_jpeg_pdf_readers_cannot_show_has_no_size()
    {
        byte[] lossless = [.. Jpeg];
        lossless[9] = 0xC3;
        byte[] twelveBit = [.. Jpeg];
        twelveBit[12] = 12;

        Assert.Null(ImageSize.Read(lossless, "image/jpeg"));
        Assert.Null(ImageSize.Read(twelveBit, "image/jpeg"));
    }

    [Theory]
    [InlineData(10_000u, 2_000u, true)]
    [InlineData(10_001u, 10u, false)]
    [InlineData(5_000u, 4_001u, false)]
    [InlineData(0u, 10u, false)]
    [InlineData(uint.MaxValue, 1u, false)]
    public void A_picture_too_large_to_decode_safely_has_no_size(uint width, uint height, bool placed) =>
        Assert.Equal(placed, ImageSize.Read(Png(width, height), "image/png") is not null);

    [Fact]
    public void A_sixteen_bit_png_counts_twice_the_memory()
    {
        Assert.Equal(new ImageSize(3_000, 3_000, 8), ImageSize.Read(Png(3_000, 3_000, depth: 16), "image/png"));
        Assert.Null(ImageSize.Read(Png(5_000, 4_000, depth: 16), "image/png"));
        Assert.NotNull(ImageSize.Read(Png(5_000, 4_000), "image/png"));
    }
}
