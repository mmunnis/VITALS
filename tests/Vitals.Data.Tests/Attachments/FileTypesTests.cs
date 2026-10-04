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
        Assert.True(FileTypes.Find("zip")!.Matches(new MemoryStream(Package(names))));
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
