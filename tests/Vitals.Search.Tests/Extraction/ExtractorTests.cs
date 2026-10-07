using System.IO.Compression;
using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using Vitals.Core.Search;
using Vitals.Search.Extraction;
using Vitals.Search.Tests.Support;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace Vitals.Search.Tests.Extraction;

/// <summary>Reading attachments' text (sub-project 4 spec 4a and 6): each type with a real file, its pages and sheets, the caps and failures.</summary>
public sealed class ExtractorTests
{
    private static readonly AttachmentTextExtractor Extractor = new();

    private static Task<ExtractedText> ExtractAsync(string extension, byte[] content, AttachmentTextExtractor? extractor = null) =>
        (extractor ?? Extractor).ExtractAsync(extension, new MemoryStream(content));

    private static AttachmentTextExtractor With(ExtractionLimits limits) => new(AttachmentTextExtractor.Defaults(), limits);

    [Fact]
    public async Task A_pdf_is_read_page_by_page()
    {
        var text = await ExtractAsync("pdf", Samples.Read("harbor-runbook.pdf"));

        Assert.Equal((ExtractionStatus.Extracted, (string?)null), (text.Status, text.Reason));
        Assert.Equal(
            [
                new ExtractedPage(1, null, "Harbor HR runbook Restart the payroll export service on hrapp01.riverton.example when the SFTP transfer times out."),
                new ExtractedPage(2, null, "Escalation Call Northwind Bank support on 555-0142 after two failed retries."),
            ],
            text.Pages);
    }

    [Fact]
    public async Task A_word_document_is_read_in_the_pages_word_last_laid_out()
    {
        var text = await ExtractAsync("docx", Samples.Read("harbor-failover.docx"));

        Assert.Equal(ExtractionStatus.Extracted, text.Status);
        Assert.Equal(
            [
                new ExtractedPage(1, null, "Harbor HR failover\nFail over the database to sqlclus01-n2 before patching.\tOwner: Dana Whitfield\nStep 1\nPause the payroll export job"),
                new ExtractedPage(2, null, "Rollback\nMove the listener back to sqlclus01-n1 and check the payroll queue."),
            ],
            text.Pages);
    }

    [Fact]
    public async Task A_workbook_is_read_sheet_by_sheet_with_their_names()
    {
        var text = await ExtractAsync("xlsx", Samples.Read("harbor-servers.xlsx"));

        Assert.Equal(ExtractionStatus.Extracted, text.Status);
        Assert.Equal(
            [
                new ExtractedPage(1, "Servers", "Host\tIP\tRole\nhrapp01.riverton.example\t10.20.30.41\tApplication\nhrdb01.riverton.example\t10.20.30.42\tDatabase"),
                new ExtractedPage(2, "Contacts", "Name\tExtension\nDana Whitfield\t4471"),
            ],
            text.Pages);
    }

    [Fact]
    public async Task A_presentation_is_read_slide_by_slide()
    {
        var text = await ExtractAsync("pptx", Samples.Read("harbor-overview.pptx"));

        Assert.Equal(ExtractionStatus.Extracted, text.Status);
        Assert.Equal(
            [
                new ExtractedPage(1, null, "Harbor HR architecture\nPayroll export flows to Northwind Bank over SFTP"),
                new ExtractedPage(2, null, "Support\nThe service desk escalates to the HR systems team"),
            ],
            text.Pages);
    }

    [Theory]
    [InlineData("txt", "harbor-notes.txt", "Harbor HR notes\nThe nightly payroll export runs at 02:00 and retries twice.\nCafé rota: Dana Whitfield")]
    [InlineData("csv", "harbor-hosts.csv", "host,ip,role\nhrapp01.riverton.example,10.20.30.41,application\nhrdb01.riverton.example,10.20.30.42,database")]
    [InlineData("md", "harbor-checklist.md", "# Harbor HR checklist\n\n- Confirm the **failover** window\n- Notify the payroll team")]
    public async Task Text_csv_and_markdown_files_are_read_as_utf8_on_one_page(string extension, string sample, string expected)
    {
        var text = await ExtractAsync(extension, Samples.Read(sample));

        Assert.Equal(ExtractionStatus.Extracted, text.Status);
        Assert.Equal([new ExtractedPage(1, null, expected)], text.Pages);
    }

    [Fact]
    public async Task Control_characters_and_broken_text_become_spaces()
    {
        var text = await ExtractAsync("txt", [.. "Harbor\u0001HR\r\nnotes "u8, 0xFF, .. " end"u8]);

        Assert.Equal("Harbor HR\n\nnotes � end", Assert.Single(text.Pages).Text);
    }

    [Theory]
    [InlineData("png", "Pictures aren't read for search (there is no OCR); only the file name is searchable.")]
    [InlineData("jpg", "Pictures aren't read for search (there is no OCR); only the file name is searchable.")]
    [InlineData("zip", "Archives aren't opened for search; only the file name is searchable.")]
    [InlineData("vsdx", "Visio drawings aren't read for search; only the file name is searchable.")]
    [InlineData("doc", "Older Office files aren't read for search; save it as .docx to make its text searchable.")]
    [InlineData("msg", "Outlook messages aren't read for search; only the file name is searchable.")]
    public async Task Pictures_archives_drawings_and_older_office_files_are_not_read(string extension, string reason)
    {
        var text = await ExtractAsync(extension, [1, 2, 3]);

        Assert.Equal((ExtractionStatus.NotRead, reason), (text.Status, text.Reason));
        Assert.Empty(text.Pages);
    }

    [Fact]
    public async Task Only_the_first_megabyte_of_text_is_kept()
    {
        var text = await ExtractAsync("txt", Encoding.UTF8.GetBytes(new string('a', 1_500_000)));

        Assert.Equal((ExtractionStatus.Partial, "Only the first 1 MB of its text is searchable."), (text.Status, text.Reason));
        Assert.Equal(1024 * 1024, Assert.Single(text.Pages).Text.Length);
    }

    [Fact]
    public async Task The_text_cap_stops_a_pdf_between_pages()
    {
        var text = await ExtractAsync("pdf", Samples.Read("harbor-runbook.pdf"), With(new ExtractionLimits { MaxTextCharacters = 40 }));

        Assert.Equal((ExtractionStatus.Partial, "Only the first 40 bytes of its text is searchable."), (text.Status, text.Reason));
        Assert.Equal([new ExtractedPage(1, null, "Harbor HR runbook Restart the payroll ex")], text.Pages);
    }

    [Fact]
    public async Task A_reader_still_going_at_the_time_limit_keeps_what_it_read()
    {
        var extractor = new AttachmentTextExtractor([new Slow(stops: true)], new ExtractionLimits { TimeLimit = TimeSpan.FromMilliseconds(200) });

        var text = await ExtractAsync("txt", [1], extractor);

        Assert.Equal((ExtractionStatus.Partial, "Only the text read in the first 0.2 seconds is searchable."), (text.Status, text.Reason));
        Assert.Equal([new ExtractedPage(1, null, "read before the limit")], text.Pages);
    }

    [Fact]
    public async Task A_reader_that_does_not_stop_is_abandoned_and_the_file_fails()
    {
        var extractor = new AttachmentTextExtractor(
            [new Slow(stops: false)],
            new ExtractionLimits { TimeLimit = TimeSpan.FromMilliseconds(100), Grace = TimeSpan.FromMilliseconds(100) });

        var text = await ExtractAsync("txt", [1], extractor);

        Assert.Equal((ExtractionStatus.Failed, "Reading it took longer than 0.1 seconds, so its text isn't searchable."), (text.Status, text.Reason));
    }

    [Theory]
    [InlineData("pdf")]
    [InlineData("docx")]
    [InlineData("xlsx")]
    [InlineData("pptx")]
    public async Task A_damaged_file_fails_with_a_reason(string extension)
    {
        var text = await ExtractAsync(extension, Encoding.ASCII.GetBytes("%PDF-1.7 PK this is not a real file"));

        Assert.Equal((ExtractionStatus.Failed, "The file couldn't be read (it may be damaged), so only its name is searchable."), (text.Status, text.Reason));
        Assert.Empty(text.Pages);
    }

    [Fact]
    public async Task A_file_larger_than_the_cap_is_not_read()
    {
        var text = await ExtractAsync("txt", new byte[2048], With(new ExtractionLimits { MaxFileBytes = 1024 }));

        Assert.Equal((ExtractionStatus.NotRead, "Files larger than 1 KB aren't read for search."), (text.Status, text.Reason));
    }

    [Fact]
    public async Task A_word_file_that_unpacks_past_the_cap_is_refused_before_it_is_read()
    {
        var bomb = WordFile(new string(' ', 3 * 1024 * 1024) + "hidden");

        var text = await ExtractAsync("docx", bomb, With(new ExtractionLimits { MaxUnpackedBytes = 1024 * 1024 }));

        Assert.True(bomb.Length < 64 * 1024, $"The test file should be small: {bomb.Length} bytes.");
        Assert.Equal((ExtractionStatus.Failed, "The file unpacks to more than 1 MB, so its text isn't read."), (text.Status, text.Reason));
    }

    [Fact]
    public async Task An_office_file_whose_package_bookkeeping_unpacks_past_its_cap_is_refused()
    {
        var bomb = WithPaddedContentTypes(WordFile("Harbor HR"), 256 * 1024);

        var text = await ExtractAsync("docx", bomb, With(new ExtractionLimits { MaxPackagePartBytes = 64 * 1024 }));

        Assert.Equal((ExtractionStatus.Failed, "The file unpacks to more than 64 KB, so its text isn't read."), (text.Status, text.Reason));
    }

    [Fact]
    public async Task A_pdf_stream_that_unpacks_past_the_cap_is_refused_before_it_is_unpacked()
    {
        var bomb = TestPdf.OnePage("BT /F1 12 Tf 72 720 Td (Harbor) Tj ET\n" + new string(' ', 3 * 1024 * 1024));

        var text = await ExtractAsync("pdf", bomb, With(new ExtractionLimits { MaxUnpackedBytes = 1024 * 1024 }));

        Assert.True(bomb.Length < 64 * 1024, $"The test file should be small: {bomb.Length} bytes.");
        Assert.Equal((ExtractionStatus.Failed, "The file unpacks to more than 1 MB, so its text isn't read."), (text.Status, text.Reason));
    }

    [Fact]
    public async Task A_pdf_without_text_is_read_and_says_so()
    {
        var text = await ExtractAsync("pdf", TestPdf.OnePage("0 0 m 100 100 l S"));

        Assert.Equal((ExtractionStatus.Extracted, "It has no text to search (a scan or pictures, perhaps)."), (text.Status, text.Reason));
        Assert.Empty(text.Pages);
    }

    [Fact]
    public async Task The_text_cap_stops_a_workbook_and_a_presentation()
    {
        var limits = With(new ExtractionLimits { MaxTextCharacters = 20 });

        var workbook = await ExtractAsync("xlsx", Samples.Read("harbor-servers.xlsx"), limits);
        var presentation = await ExtractAsync("pptx", Samples.Read("harbor-overview.pptx"), limits);

        Assert.Equal((ExtractionStatus.Partial, "Host\tIP\tRole\nhrapp01"), (workbook.Status, Assert.Single(workbook.Pages).Text));
        Assert.Equal((ExtractionStatus.Partial, "Harbor HR architectu"), (presentation.Status, Assert.Single(presentation.Pages).Text));
    }

    [Fact]
    public async Task A_pdf_that_needs_a_password_is_not_read()
    {
        var text = await ExtractAsync("pdf", TestPdf.Protected());

        Assert.Equal((ExtractionStatus.Failed, "The PDF is protected with a password, so its text isn't read."), (text.Status, text.Reason));
    }

    [Fact]
    public async Task Pages_read_before_a_stream_that_unpacks_past_the_cap_are_kept()
    {
        var pdf = TestPdf.PagesOf("BT /F1 12 Tf 72 720 Td (Restart the export) Tj ET", "BT /F1 12 Tf 72 720 Td (Harbor) Tj ET\n" + new string(' ', 3 * 1024 * 1024));

        var text = await ExtractAsync("pdf", pdf, With(new ExtractionLimits { MaxUnpackedBytes = 1024 * 1024 }));

        Assert.Equal((ExtractionStatus.Partial, "Only the text read before it unpacked to more than 1 MB is searchable."), (text.Status, text.Reason));
        Assert.Equal([new ExtractedPage(1, null, "Restart the export")], text.Pages);
    }

    [Fact]
    public async Task An_lzw_stream_that_unpacks_past_the_cap_is_refused()
    {
        var text = await ExtractAsync("pdf", TestPdf.OneLzwPage(8 * 1024 * 1024), With(new ExtractionLimits { MaxUnpackedBytes = 1024 * 1024 }));

        Assert.Equal((ExtractionStatus.Failed, "The file unpacks to more than 1 MB, so its text isn't read."), (text.Status, text.Reason));
    }

    [Fact]
    public void Lzw_streams_are_measured_as_pdfpig_unpacks_them()
    {
        var pdf = TestPdf.OneLzwPage(100_000);
        var data = pdf.AsSpan(pdf.AsSpan().IndexOf("stream\n"u8) + 7);
        data = data[..data.IndexOf("\nendstream"u8)];
        var empty = new UglyToad.PdfPig.Tokens.DictionaryToken(new Dictionary<UglyToad.PdfPig.Tokens.NameToken, UglyToad.PdfPig.Tokens.IToken>());

        var unpacked = new UglyToad.PdfPig.Filters.LzwFilter().Decode(data.ToArray(), empty, UglyToad.PdfPig.Filters.DefaultFilterProvider.Instance, 0);

        Assert.Equal(100_000, unpacked.Length);
        Assert.Equal(100_000, PdfTextExtractor.CappedFilters.LzwSize(data, earlyChange: true, long.MaxValue));
        Assert.InRange(PdfTextExtractor.CappedFilters.LzwSize(data, earlyChange: true, 1000), 1001, 99_999);
    }

    [Fact]
    public async Task Files_are_read_a_few_at_a_time_and_one_that_waits_too_long_is_left_for_later()
    {
        using var release = new ManualResetEventSlim();
        var extractor = new AttachmentTextExtractor(
            [new Blocking(release)],
            new ExtractionLimits { MaxConcurrent = 1, TimeLimit = TimeSpan.FromMilliseconds(200), Grace = TimeSpan.FromMilliseconds(100) });

        var first = ExtractAsync("txt", [1], extractor);
        var second = await ExtractAsync("txt", [1], extractor);
        release.Set();

        Assert.Equal((ExtractionStatus.Busy, AttachmentTextExtractor.BusyReason), (second.Status, second.Reason));
        Assert.Equal(ExtractionStatus.Failed, (await first).Status);
        await Task.Delay(100);
        Assert.Equal(ExtractionStatus.Extracted, (await ExtractAsync("txt", [1], new AttachmentTextExtractor([new Blocking(release)], ExtractionLimits.Default))).Status);
    }

    [Fact]
    public void Run_length_streams_are_measured_from_their_length_bytes()
    {
        // Three literal bytes, then 'x' repeated 128 times (257 - 129), then the end of the data.
        Assert.Equal(3 + 128, PdfTextExtractor.CappedFilters.RunLengthSize([2, 1, 2, 3, 129, (byte)'x', 128]));
    }

    private static byte[] WordFile(string text)
    {
        using var stream = new MemoryStream();
        using (var document = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
        {
            var main = document.AddMainDocumentPart();
            main.Document = new W.Document(new W.Body(new W.Paragraph(new W.Run(new W.Text(text) { Space = SpaceProcessingModeValues.Preserve }))));
            main.Document.Save();
        }

        return stream.ToArray();
    }

    /// <summary>The same package with <paramref name="padding"/> spaces after the content types' root element.</summary>
    private static byte[] WithPaddedContentTypes(byte[] package, int padding)
    {
        using var output = new MemoryStream();
        using (var source = new ZipArchive(new MemoryStream(package), ZipArchiveMode.Read))
        using (var target = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var entry in source.Entries)
            {
                using var read = entry.Open();
                using var copy = new MemoryStream();
                read.CopyTo(copy);
                var bytes = copy.ToArray();
                if (entry.FullName == "[Content_Types].xml")
                {
                    bytes = [.. bytes, .. Encoding.ASCII.GetBytes(new string(' ', padding))];
                }

                using var write = target.CreateEntry(entry.FullName, CompressionLevel.SmallestSize).Open();
                write.Write(bytes);
            }
        }

        return output.ToArray();
    }

    /// <summary>A reader that holds its turn until it is released, whatever the time limit says.</summary>
    private sealed class Blocking(ManualResetEventSlim release) : ITextExtractor
    {
        public IReadOnlyList<string> Extensions { get; } = ["txt"];

        public IReadOnlyList<ExtractedPage> Extract(byte[] content, TextBudget budget)
        {
            release.Wait(TimeSpan.FromSeconds(10));
            return [new ExtractedPage(1, null, "released")];
        }
    }

    /// <summary>A reader that keeps going until the time limit; one that stops returns what it "read" by then.</summary>
    private sealed class Slow(bool stops) : ITextExtractor
    {
        public IReadOnlyList<string> Extensions { get; } = ["txt"];

        public IReadOnlyList<ExtractedPage> Extract(byte[] content, TextBudget budget)
        {
            var started = DateTime.UtcNow;
            while (stops ? !budget.Stopped : DateTime.UtcNow - started < TimeSpan.FromSeconds(2))
            {
                Thread.Sleep(10);
            }

            return [new ExtractedPage(1, null, "read before the limit")];
        }
    }
}
