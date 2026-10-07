using Vitals.Data.Attachments;

namespace Vitals.Data.Tests.Attachments;

public class StorageOptionsTests
{
    [Fact]
    public void The_defaults_are_the_specs()
    {
        var options = new StorageOptions();

        Assert.Equal("App_Data/attachments", options.AttachmentsPath);
        Assert.Equal(25 * 1024 * 1024, options.MaxAttachmentBytes);
        Assert.Equal("25 MB", options.MaxSizeText);
        Assert.Equal(1024L * 1024 * 1024, options.MaxBulkExportBytes);
        Assert.Equal(["png", "jpg", "jpeg", "gif", "webp", "pdf", "docx", "xlsx", "pptx", "txt", "csv", "vsdx", "zip"], options.Extensions);
        Assert.Empty(options.Problems());
    }

    [Fact]
    public void Configured_extensions_replace_the_defaults_ignoring_case_and_dots()
    {
        var options = new StorageOptions { AllowedExtensions = [".PDF", " png ", "pdf", ""] };

        Assert.Equal(["pdf", "png"], options.Extensions);
        Assert.Empty(options.Problems());
    }

    [Fact]
    public void Script_types_and_types_that_cannot_be_checked_are_refused()
    {
        var problems = new StorageOptions { AllowedExtensions = ["pdf", "SVG", "html", "dwg"] }.Problems();

        Assert.Equal(
            [
                "Storage:AllowedExtensions may not include svg: files of that type can run scripts in a browser.",
                "Storage:AllowedExtensions may not include html: files of that type can run scripts in a browser.",
                "Storage:AllowedExtensions includes dwg, which VITALS cannot check. Supported types: png, jpg, jpeg, gif, webp, bmp, tif, tiff, pdf, zip, docx, xlsx, pptx, vsdx, doc, xls, ppt, msg, txt, log, csv, md.",
            ],
            problems);
    }

    [Fact]
    public void A_folder_a_sensible_size_and_one_type_are_needed()
    {
        var problems = new StorageOptions { AttachmentsPath = " ", BulkExportsPath = "", MaxAttachmentBytes = 0, MaxBulkExportBytes = 0, AllowedExtensions = [] }.Problems();

        Assert.Equal(
            [
                "Storage:AttachmentsPath must name a folder.",
                "Storage:BulkExportsPath must name a folder.",
                "Storage:MaxAttachmentBytes must be from 1 to 1073741824.",
                "Storage:MaxBulkExportBytes must be from 1 to 68719476736.",
                "Storage:AllowedExtensions must allow at least one file type.",
            ],
            problems);
    }

    [Theory]
    [InlineData("/data/vitals/attachments", "/data/vitals/attachments")]
    [InlineData("/data/vitals/attachments", "/data/vitals/attachments/bulk")]
    [InlineData("/data/vitals/attachments", "/data/vitals")]
    [InlineData("/data/vitals/attachments", "/DATA/vitals/Attachments/")]
    public void Bulk_exports_need_a_folder_of_their_own_apart_from_the_attachments(string attachments, string bulk)
    {
        var problems = new StorageOptions { AttachmentsPath = attachments, BulkExportsPath = bulk }.Problems();

        Assert.Equal(["Storage:BulkExportsPath must be a folder of its own, not the attachments folder or a folder inside or around it."], problems);
        Assert.Empty(new StorageOptions { AttachmentsPath = attachments, BulkExportsPath = "/data/vitals/attachments-bulk" }.Problems());
    }

    [Theory]
    [InlineData(26214400, "25 MB")]
    [InlineData(524288, "512 KB")]
    [InlineData(1536, "1,536 bytes")]
    [InlineData(1000, "1,000 bytes")]
    public void Sizes_read_naturally(long bytes, string text)
    {
        Assert.Equal(text, StorageOptions.Size(bytes));
    }
}
