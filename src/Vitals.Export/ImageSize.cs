using System.Buffers.Binary;

namespace Vitals.Export;

/// <summary>
/// The pixel size of a PNG, JPEG or GIF, read from its header without decoding it: Word sizes a picture with it, and PDF
/// refuses a picture that would take too much memory to decode (a small file can hold a very large picture). Null when
/// the bytes aren't the type they claim, the header can't be read, the picture is wider or taller than
/// <see cref="MaxSide"/> pixels, holds more than <see cref="MaxPixels"/> or decodes to more than
/// <see cref="MaxDecodedBytes"/> (a 16-bit PNG takes twice the memory), or it is a JPEG that isn't baseline, extended or
/// progressive with 8-bit samples (the kinds PDF readers show); such a picture is listed, not shown.
/// </summary>
internal readonly record struct ImageSize(int Width, int Height, int BytesPerPixel = 4)
{
    public const int MaxSide = 10_000;

    public const long MaxPixels = 20_000_000;

    public const long MaxDecodedBytes = 80_000_000;

    /// <summary>About what decoding the picture takes, in bytes.</summary>
    public long DecodedBytes => (long)Width * Height * BytesPerPixel;

    public static ImageSize? Read(byte[] content, string contentType)
    {
        ArgumentNullException.ThrowIfNull(content);
        var size = contentType switch
        {
            "image/png" => Png(content),
            "image/jpeg" => Jpeg(content),
            "image/gif" => Gif(content),
            _ => null,
        };
        return size is { Width: > 0 and <= MaxSide, Height: > 0 and <= MaxSide } s && (long)s.Width * s.Height <= MaxPixels && s.DecodedBytes <= MaxDecodedBytes ? s : null;
    }

    /// <summary>The IHDR chunk: width, height, then the bit depth (16 doubles the memory a pixel takes).</summary>
    private static ImageSize? Png(ReadOnlySpan<byte> bytes) =>
        bytes.Length >= 25 && bytes[..8].SequenceEqual(PngSignature) && bytes.Slice(12, 4).SequenceEqual("IHDR"u8)
            ? new ImageSize(Clamp(BinaryPrimitives.ReadUInt32BigEndian(bytes.Slice(16, 4))), Clamp(BinaryPrimitives.ReadUInt32BigEndian(bytes.Slice(20, 4))), bytes[24] == 16 ? 8 : 4)
            : null;

    private static ImageSize? Gif(ReadOnlySpan<byte> bytes) =>
        bytes.Length >= 10 && (bytes[..6].SequenceEqual("GIF87a"u8) || bytes[..6].SequenceEqual("GIF89a"u8))
            ? new ImageSize(BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(6, 2)), BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(8, 2)))
            : null;

    /// <summary>The first frame header (SOF0 to SOF15, not DHT, JPG or DAC) after the start of the image: SOF0, 1 or 2 at 8 bits.</summary>
    private static ImageSize? Jpeg(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 4 || bytes[0] != 0xFF || bytes[1] != 0xD8)
        {
            return null;
        }

        var at = 2;
        while (at + 3 < bytes.Length)
        {
            if (bytes[at] != 0xFF)
            {
                return null;
            }

            var marker = bytes[at + 1];
            if (marker == 0xFF)
            {
                at++;
                continue;
            }

            if (marker is 0x01 or (>= 0xD0 and <= 0xD7))
            {
                at += 2;
                continue;
            }

            if (marker is 0xD9 or 0xDA)
            {
                return null;
            }

            var length = BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(at + 2, 2));
            if (length < 2)
            {
                return null;
            }

            if (marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
            {
                return at + 9 <= bytes.Length && (marker is 0xC0 or 0xC1 or 0xC2) && bytes[at + 4] == 8
                    ? new ImageSize(BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(at + 7, 2)), BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(at + 5, 2)))
                    : null;
            }

            at += 2 + length;
        }

        return null;
    }

    private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static int Clamp(uint value) => value > int.MaxValue ? int.MaxValue : (int)value;
}
