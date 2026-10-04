using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Vitals.Data.Attachments;

namespace Vitals.Data.Tests.Attachments;

public class FileTypesTests
{
    public static readonly TheoryData<string, byte[]> Matching = new()
    {
        { "png", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13] },
        { "jpg", [0xFF, 0xD8, 0xFF, 0xE0, 0, 16] },
        { "jpeg", [0xFF, 0xD8, 0xFF, 0xE1, 0, 16] },
        { "gif", "GIF89a\u0001\u0000"u8.ToArray() },
        { "gif", "GIF87a\u0001\u0000"u8.ToArray() },
        { "webp", "RIFF\u0024\u0000\u0000\u0000WEBPVP8 "u8.ToArray() },
        { "bmp", "BM6\u0000\u0000\u0000"u8.ToArray() },
        { "tif", "II*\u0000\u0008\u0000"u8.ToArray() },
        { "tiff", "MM\u0000*\u0000\u0008"u8.ToArray() },
        { "pdf", "%PDF-1.7\n%âãÏÓ"u8.ToArray() },
        { "pdf", "\r\n\r\n%PDF-1.4"u8.ToArray() },
        { "zip", Package("notes/readme.txt") },
        { "docx", Package("[Content_Types].xml", "word/document.xml") },
        { "xlsx", Package("[Content_Types].xml", "xl/workbook.xml") },
        { "pptx", Package("[Content_Types].xml", "ppt/presentation.xml") },
        { "vsdx", Package("[Content_Types].xml", "visio/document.xml") },
        { "doc", [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0, 0] },
        { "msg", [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0, 0] },
        { "txt", "Restart the export service, then rerun the feed."u8.ToArray() },
        { "csv", "host,ip\nhrapp-p01,10.20.4.11\n"u8.ToArray() },
        { "txt", [0xFF, 0xFE, (byte)'h', 0, (byte)'i', 0] },
    };

    public static readonly TheoryData<string, byte[]> NotMatching = new()
    {
        { "png", [0xFF, 0xD8, 0xFF, 0xE0, 0, 16] },
        { "png", "<html><script>alert(1)</script></html>"u8.ToArray() },
        { "png", [] },
        { "jpg", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A] },
        { "gif", "GIF90a"u8.ToArray() },
        { "webp", "RIFF\u0024\u0000\u0000\u0000AVI LIST"u8.ToArray() },
        { "pdf", "Not a PDF at all"u8.ToArray() },
        { "docx", Package("[Content_Types].xml", "xl/workbook.xml") },
        { "docx", Package("word/document.xml") },
        { "zip", "PK\u0003\u0004 then nothing an archive needs"u8.ToArray() },
        { "xlsx", [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1] },
        { "txt", [(byte)'M', (byte)'Z', 0x90, 0, 3, 0] },
    };

    [Theory]
    [MemberData(nameof(Matching))]
    public void Content_that_matches_its_extension_is_recognised(string extension, byte[] content)
    {
        Assert.True(FileTypes.Find(extension)!.Matches(new MemoryStream(content)));
    }

    [Theory]
    [MemberData(nameof(NotMatching))]
    public void Content_that_does_not_match_its_extension_is_refused(string extension, byte[] content)
    {
        Assert.False(FileTypes.Find(extension)!.Matches(new MemoryStream(content)));
    }

    [Fact]
    public void A_package_with_more_entries_than_any_office_file_is_refused_without_reading_them()
    {
        var names = new[] { "[Content_Types].xml", "word/document.xml" }.Concat(Enumerable.Range(1, 10_000).Select(i => $"word/media/{i}.bin")).ToArray();

        Assert.False(FileTypes.Find("docx")!.Matches(new MemoryStream(Package(names))));
        Assert.False(FileTypes.Find("zip")!.Matches(new MemoryStream(Package(names))));
    }

    [Fact]
    public void A_plain_zip_gets_the_same_directory_guard_but_may_hold_a_macro_project()
    {
        var small = Package("notes/readme.txt", "scripts/vbaProject.bin");
        var oversized = Package("notes/readme.txt");
        BinaryPrimitives.WriteUInt16LittleEndian(oversized.AsSpan(oversized.Length - 22 + 10), 60_000);
        var hugeDirectory = Package("notes/readme.txt");
        BinaryPrimitives.WriteUInt32LittleEndian(hugeDirectory.AsSpan(hugeDirectory.Length - 22 + 12), 5 * 1024 * 1024);
        var elsewhere = Package("notes/readme.txt");
        BinaryPrimitives.WriteUInt16LittleEndian(elsewhere.AsSpan(elsewhere.Length - 22 + 4), 1);

        Assert.True(FileTypes.Find("zip")!.Matches(new MemoryStream(small)));
        Assert.False(FileTypes.Find("zip")!.Matches(new MemoryStream(oversized)));
        Assert.False(FileTypes.Find("zip")!.Matches(new MemoryStream(hugeDirectory)));
        Assert.False(FileTypes.Find("zip")!.Matches(new MemoryStream(elsewhere)));
    }

    [Fact]
    public void A_zip_whose_directory_is_not_there_is_refused_whatever_its_first_bytes_say()
    {
        // A local file header's signature, then HTML, then an end record that claims one entry in a directory of no size.
        var end = new byte[22];
        "PK\u0005\u0006"u8.CopyTo(end);
        BinaryPrimitives.WriteUInt16LittleEndian(end.AsSpan(8), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(end.AsSpan(10), 1);
        var fake = Encoding.UTF8.GetBytes("PK\u0003\u0004<html><script>alert(1)</script></html>").Concat(end).ToArray();

        Assert.False(FileTypes.Find("zip")!.Matches(new MemoryStream(fake)));
    }

    [Fact]
    public void A_zip64_zip_is_refused()
    {
        Assert.False(FileTypes.Find("zip")!.Matches(new MemoryStream(Zip64Package("notes/readme.txt"))));
    }

    [Fact]
    public void A_zip64_package_is_refused_even_with_a_small_entry_count()
    {
        // The end record keeps the real entry count and size but marks the directory offset as 0xFFFFFFFF, so the
        // reader takes the real offset from the Zip64 records: it would read a directory these checks never measured.
        var zip64 = Zip64Package("[Content_Types].xml", "word/document.xml");

        Assert.False(FileTypes.Find("docx")!.Matches(new MemoryStream(zip64)));
        Assert.True(FileTypes.Find("docx")!.Matches(new MemoryStream(Package("[Content_Types].xml", "word/document.xml"))));
    }

    [Theory]
    [InlineData("docx", "word/document.xml", "word/vbaProject.bin")]
    [InlineData("xlsx", "xl/workbook.xml", "xl/vbaProject.bin")]
    [InlineData("pptx", "ppt/presentation.xml", "ppt/VBAPROJECT.BIN")]
    [InlineData("vsdx", "visio/document.xml", "visio/vbaProject.bin")]
    public void An_office_package_with_a_macro_project_is_refused(string extension, string part, string macros)
    {
        Assert.True(FileTypes.Find(extension)!.Matches(new MemoryStream(Package("[Content_Types].xml", part))));
        Assert.False(FileTypes.Find(extension)!.Matches(new MemoryStream(Package("[Content_Types].xml", part, macros))));
    }

    [Theory]
    [InlineData("png", "image/png", true)]
    [InlineData("JPG", "image/jpeg", true)]
    [InlineData("gif", "image/gif", true)]
    [InlineData("webp", "image/webp", true)]
    [InlineData("bmp", "image/bmp", false)]
    [InlineData("pdf", "application/pdf", false)]
    [InlineData("txt", "text/plain", false)]
    [InlineData("docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", false)]
    public void Only_the_four_web_image_types_are_shown_inline(string extension, string contentType, bool inline)
    {
        var type = FileTypes.Find(extension)!;

        Assert.Equal((contentType, inline), (type.ContentType, type.Inline));
    }

    [Theory]
    [InlineData("svg")]
    [InlineData("HTML")]
    [InlineData("htm")]
    [InlineData("xhtml")]
    [InlineData("js")]
    public void Types_that_run_scripts_are_forbidden_and_unknown(string extension)
    {
        Assert.True(FileTypes.IsForbidden(extension));
        Assert.Null(FileTypes.Find(extension));
    }

    [Theory]
    [InlineData("harbor-architecture.png", "harbor-architecture.png")]
    [InlineData(@"C:\Users\mmunnis\Desktop\contract.pdf", "contract.pdf")]
    [InlineData("../../etc/passwd", "passwd")]
    [InlineData("invoice\u202Efdp.exe", "invoicefdp.exe")]
    [InlineData("line\r\nbreak.txt", "linebreak.txt")]
    [InlineData("  report.pdf. ", "report.pdf")]
    [InlineData("evil.png. .", "evil.png")]
    [InlineData("evil.png . . ", "evil.png")]
    [InlineData("a.png\u200B", "a.png")]
    [InlineData("a.p\u200Cn\u200Dg", "a.png")]
    [InlineData("a.png\u2060", "a.png")]
    [InlineData("\uFEFFa.png", "a.png")]
    [InlineData("soft\u00ADhyphen.txt", "softhyphen.txt")]
    [InlineData("tagged.png\U000E0067\U000E007F", "tagged.png")]
    [InlineData("\u200B\u200B.", null)]
    [InlineData("   ", null)]
    [InlineData("folder/", null)]
    [InlineData(null, null)]
    public void Uploaded_names_are_cleaned(string? uploaded, string? expected)
    {
        Assert.Equal(expected, FileTypes.CleanFileName(uploaded));
    }

    [Fact]
    public void A_long_name_keeps_its_extension()
    {
        var clean = FileTypes.CleanFileName(new string('n', 300) + ".pdf")!;

        Assert.Equal(255, clean.Length);
        Assert.EndsWith("n.pdf", clean, StringComparison.Ordinal);
        Assert.Equal("pdf", FileTypes.ExtensionOf(clean));
        Assert.Equal(string.Empty, FileTypes.ExtensionOf("README"));
    }

    /// <summary>
    /// A package as <see cref="Package"/> builds it, but with Zip64 end records (short ones, with the real values) before
    /// an end record whose directory offset is 0xFFFFFFFF, the way a large archive is written.
    /// </summary>
    private static byte[] Zip64Package(params string[] entries)
    {
        var zip = Package(entries);
        var end = zip.Length - 22;
        var count = BinaryPrimitives.ReadUInt16LittleEndian(zip.AsSpan(end + 10));
        var size = BinaryPrimitives.ReadUInt32LittleEndian(zip.AsSpan(end + 12));
        var offset = BinaryPrimitives.ReadUInt32LittleEndian(zip.AsSpan(end + 16));
        using var result = new MemoryStream();
        using (var writer = new BinaryWriter(result))
        {
            writer.Write(zip.AsSpan(0, end));
            writer.Write(0x06064b50u);
            writer.Write(44ul);
            writer.Write((ushort)45);
            writer.Write((ushort)45);
            writer.Write(0u);
            writer.Write(0u);
            writer.Write((ulong)count);
            writer.Write((ulong)count);
            writer.Write((ulong)size);
            writer.Write((ulong)offset);
            writer.Write(0x07064b50u);
            writer.Write(0u);
            writer.Write((ulong)end);
            writer.Write(1u);
            var record = zip.AsSpan(end, 22).ToArray();
            BinaryPrimitives.WriteUInt32LittleEndian(record.AsSpan(16), uint.MaxValue);
            writer.Write(record);
        }

        return result.ToArray();
    }

    private static byte[] Package(params string[] entries)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var entry in entries)
            {
                using var writer = new StreamWriter(zip.CreateEntry(entry).Open(), Encoding.UTF8);
                writer.Write("<x/>");
            }
        }

        return buffer.ToArray();
    }
}
