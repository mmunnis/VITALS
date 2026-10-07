using System.IO.Compression;
using System.Text;
using Vitals.Core.Search;
using Vitals.Search.Extraction;
using Vitals.Search.Tests.Support;

namespace Vitals.Search.Tests.Extraction;

/// <summary>Files are read alone, so the memory one uses can be measured.</summary>
[CollectionDefinition(nameof(MemoryTests), DisableParallelization = true)]
public sealed class MemoryCollection;

/// <summary>A small hostile file must not make the server use a lot of memory (sub-project 4 spec 5).</summary>
[Collection(nameof(MemoryTests))]
public sealed class MemoryTests
{
    private const long Allowed = 16 * 1024 * 1024;

    [Fact]
    public async Task An_lzw_bomb_is_refused_before_it_is_unpacked()
    {
        var bomb = TestPdf.OneLzwPage(64 * 1024 * 1024);
        var extractor = new AttachmentTextExtractor(AttachmentTextExtractor.Defaults(), new ExtractionLimits { MaxUnpackedBytes = 1024 * 1024 });

        var (text, allocated) = await MeasureAsync(() => extractor.ExtractAsync("pdf", new MemoryStream(bomb)));

        Assert.Equal(ExtractionStatus.Failed, text.Status);
        Assert.True(allocated < Allowed, $"Reading a {bomb.Length / 1024} KB PDF allocated {allocated / (1024 * 1024)} MB.");
    }

    [Fact]
    public async Task One_enormous_text_node_in_a_word_file_is_never_held_whole()
    {
        var document = WordFileWithText(new string('a', 1024 * 1024), times: 32);

        var (text, allocated) = await MeasureAsync(() => new AttachmentTextExtractor().ExtractAsync("docx", new MemoryStream(document)));

        Assert.Equal(ExtractionStatus.Partial, text.Status);
        Assert.Equal(1024 * 1024, Assert.Single(text.Pages).Text.Length);
        Assert.True(allocated < Allowed, $"Reading a {document.Length / 1024} KB Word file allocated {allocated / (1024 * 1024)} MB.");
    }

    private static async Task<(ExtractedText Text, long Allocated)> MeasureAsync(Func<Task<ExtractedText>> extract)
    {
        var before = GC.GetTotalAllocatedBytes(precise: true);
        var text = await extract();
        return (text, GC.GetTotalAllocatedBytes(precise: true) - before - text.Pages.Sum(p => p.Text.Length * 2L));
    }

    /// <summary>A Word file whose one paragraph is <paramref name="chunk"/> repeated <paramref name="times"/> times.</summary>
    private static byte[] WordFileWithText(string chunk, int times)
    {
        using var zipped = new MemoryStream();
        using (var zip = new ZipArchive(zipped, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Add(string name, string text)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name, CompressionLevel.SmallestSize).Open(), Encoding.UTF8);
                writer.Write(text);
            }

            Add("[Content_Types].xml", """<?xml version="1.0"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/></Types>""");
            Add("_rels/.rels", """<?xml version="1.0"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="r1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/></Relationships>""");
            using var body = new StreamWriter(zip.CreateEntry("word/document.xml", CompressionLevel.SmallestSize).Open(), Encoding.UTF8);
            body.Write("""<?xml version="1.0"?><w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:body><w:p><w:r><w:t>""");
            for (var i = 0; i < times; i++)
            {
                body.Write(chunk);
            }

            body.Write("</w:t></w:r></w:p></w:body></w:document>");
        }

        return zipped.ToArray();
    }
}
