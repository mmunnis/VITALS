using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data;
using Vitals.Data.Attachments;

namespace Vitals.Api.Tests;

public class AttachmentEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52];
    private static readonly byte[] PdfBytes = "%PDF-1.7\n1 0 obj\n<<>>\nendobj\n%%EOF"u8.ToArray();

    [Fact]
    public async Task An_editor_uploads_a_picture_and_anyone_who_reads_gets_it_back_inline()
    {
        var (editor, system) = await SystemAsync();

        var response = await editor.Client.PostAsync(Url(system), Form("harbor-architecture.png", PngBytes, "text/html"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var attachment = await response.JsonAsync();
        Assert.Equal($"/api/v1/attachments/{attachment.Id()}", response.Headers.Location?.OriginalString);
        Assert.Equal(("harbor-architecture.png", "image/png", 16L, true), (attachment["fileName"]!.GetValue<string>(), attachment["contentType"]!.GetValue<string>(), attachment["sizeBytes"]!.GetValue<long>(), attachment["inline"]!.GetValue<bool>()));
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(PngBytes)), attachment["sha256"]!.GetValue<string>());
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);
        var listed = Assert.Single((await reader.Client.GetFromJsonAsync<JsonArray>(Url(system)))!)!;
        Assert.Equal((attachment.Id(), true, true), (listed.Id(), listed["available"]!.GetValue<bool>(), attachment["available"]!.GetValue<bool>()));
        var download = await reader.Client.GetAsync($"/api/v1/attachments/{attachment.Id()}");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(PngBytes, await download.Content.ReadAsByteArrayAsync());
        Assert.Equal("image/png", download.Content.Headers.ContentType?.MediaType);
        Assert.Equal("inline", download.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("harbor-architecture.png", download.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        Assert.Equal("nosniff", Assert.Single(download.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("DENY", Assert.Single(download.Headers.GetValues("X-Frame-Options")));
        Assert.Equal("default-src 'none'; style-src 'unsafe-inline'; sandbox", Assert.Single(download.Headers.GetValues("Content-Security-Policy")));
        Assert.True(download.Headers.CacheControl!.NoStore);
        Assert.Equal("same-origin", Assert.Single(download.Headers.GetValues("Cross-Origin-Resource-Policy")));
    }

    [Fact]
    public async Task Other_files_download_as_attachments_under_a_safely_encoded_name()
    {
        var (editor, system) = await SystemAsync();
        var attachment = await UploadAsync(editor, system, "Vertrag für Q3 (Entwurf).pdf", PdfBytes);

        var download = await editor.Client.GetAsync($"/api/v1/attachments/{attachment.Id()}");

        Assert.Equal("application/pdf", download.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("Vertrag für Q3 (Entwurf).pdf", download.Content.Headers.ContentDisposition?.FileNameStar);
        Assert.Equal("nosniff", Assert.Single(download.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("same-origin", Assert.Single(download.Headers.GetValues("Cross-Origin-Resource-Policy")));
    }

    [Theory]
    [InlineData("diagram.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" onload=\"alert(1)\"/>", ".svg files are not allowed. Allowed types: png, jpg, jpeg, gif, webp, pdf, docx, xlsx, pptx, txt, csv, vsdx, zip.")]
    [InlineData("runbook.html", "<script>alert(1)</script>", ".html files are not allowed. Allowed types: png, jpg, jpeg, gif, webp, pdf, docx, xlsx, pptx, txt, csv, vsdx, zip.")]
    [InlineData("contract.pdf", "<html><body>not a pdf</body></html>", "The file's content is not a .pdf file.")]
    public async Task Disallowed_or_disguised_files_are_validation_problems_at_file(string fileName, string content, string message)
    {
        var (editor, system) = await SystemAsync();

        var errors = await (await editor.Client.PostAsync(Url(system), Form(fileName, System.Text.Encoding.UTF8.GetBytes(content)))).ErrorsAsync();

        Assert.Equal([message], errors["file"]);
        Assert.Empty((await editor.Client.GetFromJsonAsync<JsonArray>(Url(system)))!);
    }

    [Fact]
    public async Task An_upload_needs_a_file_part()
    {
        var (editor, system) = await SystemAsync();
        using var form = new MultipartFormDataContent { { new StringContent("hello"), "note" } };

        var errors = await (await editor.Client.PostAsync(Url(system), form)).ErrorsAsync();

        Assert.Equal(["Choose a file to upload."], errors["file"]);
    }

    [Theory]
    [InlineData(1, 20_000)]
    [InlineData(17, 10)]
    public async Task A_form_with_too_many_or_too_long_extra_values_is_refused_and_nothing_is_stored(int extraValues, int valueLength)
    {
        var (editor, system) = await SystemAsync();
        var filesBefore = await StoredChunksAsync();
        using var form = Form("harbor-architecture.png", PngBytes);
        for (var i = 0; i < extraValues; i++)
        {
            form.Add(new StringContent(new string('x', valueLength)), $"note{i}");
        }

        var response = await editor.Client.PostAsync(Url(system), form);

        Assert.Equal(["The upload may hold only the file and a few short values."], (await response.ErrorsAsync())["file"]);
        Assert.Empty((await editor.Client.GetFromJsonAsync<JsonArray>(Url(system)))!);
        Assert.Equal(filesBefore, await StoredChunksAsync());
    }

    private async Task<int> StoredChunksAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().AttachmentChunks.CountAsync();
    }

    [Fact]
    public async Task A_file_larger_than_the_apis_body_limit_but_within_the_attachment_limit_is_accepted()
    {
        var (editor, system) = await SystemAsync();
        var large = new byte[5 * 1024 * 1024];
        PngBytes.CopyTo(large, 0);

        var response = await editor.Client.PostAsync(Url(system), Form("site-photo.png", large));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(large.Length, (await response.JsonAsync())["sizeBytes"]!.GetValue<long>());
    }

    [Fact]
    public async Task A_file_over_the_attachment_limit_is_refused_with_the_limit_named()
    {
        var limited = factory.With(("Storage:MaxAttachmentBytes", "1048576"));
        var (editor, system) = await SystemAsync(limited);
        var tooLarge = new byte[2 * 1024 * 1024];
        var justOver = new byte[(1024 * 1024) + 1];
        PngBytes.CopyTo(tooLarge, 0);
        PngBytes.CopyTo(justOver, 0);

        var refused = await editor.Client.PostAsync(Url(system), Form("site-photo.png", tooLarge));
        var errors = await (await editor.Client.PostAsync(Url(system), Form("site-photo.png", justOver))).ErrorsAsync();

        Assert.Equal("The file is larger than the limit of 1 MB.", await refused.ProblemTitleAsync(HttpStatusCode.RequestEntityTooLarge));
        Assert.Equal(["The file is larger than the limit of 1 MB."], errors["file"]);
    }

    [Fact]
    public async Task Readers_learn_the_size_limit_and_the_allowed_types_before_they_upload()
    {
        var limited = factory.With(("Storage:MaxAttachmentBytes", "1048576"), ("Storage:AllowedExtensions:0", ".PNG"), ("Storage:AllowedExtensions:1", "pdf"));
        var reader = await ApiSession.WithRoleAsync(limited, Roles.Reader);

        var limits = await (await reader.Client.GetAsync("/api/v1/attachments/limits")).JsonAsync();
        var defaults = await (await (await ApiSession.WithRoleAsync(factory, Roles.Reader)).Client.GetAsync("/api/v1/attachments/limits")).JsonAsync();

        Assert.Equal((1048576L, "1 MB"), (limits["maxBytes"]!.GetValue<long>(), limits["maxSizeText"]!.GetValue<string>()));
        Assert.Equal(["png", "pdf"], limits["extensions"]!.AsArray().Select(e => e!.GetValue<string>()));
        Assert.Equal((26214400L, "25 MB"), (defaults["maxBytes"]!.GetValue<long>(), defaults["maxSizeText"]!.GetValue<string>()));
        Assert.Equal(StorageOptions.DefaultExtensions, defaults["extensions"]!.AsArray().Select(e => e!.GetValue<string>()));
    }

    [Fact]
    public async Task Signed_out_visitors_cannot_read_the_upload_limits()
    {
        var anonymous = await ApiSession.StartAsync(factory);

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.Client.GetAsync("/api/v1/attachments/limits")).StatusCode);
    }

    [Fact]
    public async Task A_chunked_upload_over_the_attachment_limit_gets_the_same_413_as_one_with_a_length()
    {
        var limited = factory.With(("Storage:MaxAttachmentBytes", "1048576"));
        var (editor, system) = await SystemAsync(limited);
        var tooLarge = new byte[2 * 1024 * 1024];
        PngBytes.CopyTo(tooLarge, 0);
        using var form = new ChunkedContent(Form("site-photo.png", tooLarge));
        Assert.Null(form.Headers.ContentLength);

        var refused = await editor.Client.PostAsync(Url(system), form);

        Assert.Equal("The file is larger than the limit of 1 MB.", await refused.ProblemTitleAsync(HttpStatusCode.RequestEntityTooLarge));
        Assert.Empty((await editor.Client.GetFromJsonAsync<JsonArray>(Url(system)))!);
    }

    [Fact]
    public async Task A_chunked_upload_within_the_limit_is_accepted()
    {
        var (editor, system) = await SystemAsync();
        using var form = new ChunkedContent(Form("site-photo.png", PngBytes));

        var response = await editor.Client.PostAsync(Url(system), form);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(PngBytes.Length, (await response.JsonAsync())["sizeBytes"]!.GetValue<long>());
    }

    [Fact]
    public async Task Only_the_first_file_part_is_stored_when_several_are_sent()
    {
        var (editor, system) = await SystemAsync();
        var second = new ByteArrayContent(PdfBytes);
        using var form = Form("first.png", PngBytes);
        form.Add(second, "file", "second.pdf");

        var response = await editor.Client.PostAsync(Url(system), form);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("first.png", (await response.JsonAsync())["fileName"]!.GetValue<string>());
        Assert.Equal(["first.png"], (await editor.Client.GetFromJsonAsync<JsonArray>(Url(system)))!.Select(a => a!["fileName"]!.GetValue<string>()));
    }

    [Fact]
    public async Task An_upload_that_is_not_a_multipart_form_is_an_unsupported_media_type()
    {
        var (editor, system) = await SystemAsync();
        using var urlencoded = new FormUrlEncodedContent([new("file", "harbor-architecture.png")]);
        using var json = JsonContent.Create(new { file = "harbor-architecture.png" });

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, (await editor.Client.PostAsync(Url(system), urlencoded)).StatusCode);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, (await editor.Client.PostAsync(Url(system), json)).StatusCode);
        Assert.Empty((await editor.Client.GetFromJsonAsync<JsonArray>(Url(system)))!);
    }

    [Fact]
    public async Task Readers_cannot_upload_or_delete_and_uploads_need_the_antiforgery_token()
    {
        var (editor, system) = await SystemAsync();
        var attachment = await UploadAsync(editor, system, "harbor-architecture.png", PngBytes);
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.PostAsync(Url(system), Form("rack.png", PngBytes))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.DeleteAsync($"/api/v1/attachments/{attachment.Id()}")).StatusCode);
        editor.SendXsrfHeader = false;
        Assert.Equal(AntiforgeryMiddleware.Title, await (await editor.Client.PostAsync(Url(system), Form("rack.png", PngBytes))).ProblemTitleAsync(HttpStatusCode.BadRequest));
        var tokenInTheForm = Form("rack.png", PngBytes);
        tokenInTheForm.Add(new StringContent(editor.XsrfToken!), "__RequestVerificationToken");
        Assert.Equal(AntiforgeryMiddleware.Title, await (await editor.Client.PostAsync(Url(system), tokenInTheForm)).ProblemTitleAsync(HttpStatusCode.BadRequest));
        Assert.Equal(HttpStatusCode.Unauthorized, (await new ApiSession(factory).Client.GetAsync($"/api/v1/attachments/{attachment.Id()}")).StatusCode);
    }

    [Fact]
    public async Task Archived_records_keep_their_attachments_readable_but_take_no_changes()
    {
        var (editor, system) = await SystemAsync();
        var attachment = await UploadAsync(editor, system, "harbor-architecture.png", PngBytes);
        await editor.Client.DeleteAsync($"/api/v1/systems/{system.Id()}");
        const string archived = "This record is archived. Restore it before changing its attachments.";

        Assert.Equal(archived, await (await editor.Client.PostAsync(Url(system), Form("rack.png", PngBytes))).ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal(archived, await (await editor.Client.DeleteAsync($"/api/v1/attachments/{attachment.Id()}")).ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal(HttpStatusCode.OK, (await editor.Client.GetAsync($"/api/v1/attachments/{attachment.Id()}")).StatusCode);
    }

    [Fact]
    public async Task An_attachment_used_by_the_record_stays_until_the_record_lets_go()
    {
        var (editor, system) = await SystemAsync();
        var attachment = await UploadAsync(editor, system, "harbor-architecture.png", PngBytes);
        var update = RecordApi.UpdateOf(system);
        update["values"] = new JsonObject { ["diagrams"] = new JsonObject { ["attachmentIds"] = new JsonArray(attachment.Id()) } };
        update["extraFields"] = new JsonArray(new JsonObject { ["key"] = "diagrams", ["section"] = "overview", ["label"] = "Diagrams", ["type"] = "attachment" });
        var saved = await (await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", update)).JsonAsync();

        var refused = await editor.Client.DeleteAsync($"/api/v1/attachments/{attachment.Id()}");

        Assert.Equal("This attachment is still used in the record. Remove it from the record first.", await refused.ProblemTitleAsync(HttpStatusCode.Conflict));
        var release = RecordApi.UpdateOf(saved);
        release["values"] = new JsonObject();
        Assert.Equal(HttpStatusCode.OK, (await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", release)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await editor.Client.DeleteAsync($"/api/v1/attachments/{attachment.Id()}")).StatusCode);
        Assert.Equal("This attachment does not exist.", await (await editor.Client.GetAsync($"/api/v1/attachments/{attachment.Id()}")).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Uploads_and_deletes_are_in_the_records_history_and_leave_its_stamp_alone()
    {
        var (editor, system) = await SystemAsync();
        var attachment = await UploadAsync(editor, system, "harbor-architecture.png", PngBytes);
        await editor.Client.DeleteAsync($"/api/v1/attachments/{attachment.Id()}");

        var history = (await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/records/{system.Id()}/audit"))!["items"]!.AsArray();
        var read = (await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems/{system.Id()}"))!;

        Assert.Equal(["delete", "create"], history.Where(e => e!["entityType"]!.GetValue<string>() == "Attachment").Select(e => e!["action"]!.GetValue<string>()));
        Assert.Equal(system.Stamp(), read.Stamp());
        Assert.Equal(system["updatedAt"]!.GetValue<DateTime>(), read["updatedAt"]!.GetValue<DateTime>());
    }

    [Fact]
    public async Task Unknown_records_and_attachments_are_not_found()
    {
        var (editor, _) = await SystemAsync();

        Assert.Equal("This system or component does not exist.", await (await editor.Client.GetAsync($"/api/v1/records/{Guid.NewGuid()}/attachments")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This system or component does not exist.", await (await editor.Client.PostAsync($"/api/v1/records/{Guid.NewGuid()}/attachments", Form("rack.png", PngBytes))).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This attachment does not exist.", await (await editor.Client.GetAsync($"/api/v1/attachments/{Guid.NewGuid()}")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This attachment does not exist.", await (await editor.Client.DeleteAsync($"/api/v1/attachments/{Guid.NewGuid()}")).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    /// <summary>The same content sent without a length, so the server reads it chunk by chunk.</summary>
    private sealed class ChunkedContent : HttpContent
    {
        private readonly HttpContent _inner;

        public ChunkedContent(HttpContent inner)
        {
            _inner = inner;
            foreach (var header in inner.Headers.Where(h => !h.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase)))
            {
                Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
        }

        protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context) => _inner.CopyToAsync(stream);

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    private static string Url(JsonObject system) => $"/api/v1/records/{system.Id()}/attachments";

    /// <summary>A form with one file part named file, as a browser sends it. The part's content type is the client's, and is ignored.</summary>
    private static MultipartFormDataContent Form(string fileName, byte[] content, string contentType = "application/octet-stream")
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        return new MultipartFormDataContent { { file, "file", fileName } };
    }

    private static async Task<JsonObject> UploadAsync(ApiSession session, JsonObject system, string fileName, byte[] content)
    {
        var response = await session.Client.PostAsync(Url(system), Form(fileName, content));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.JsonAsync();
    }

    private async Task<(ApiSession Editor, JsonObject System)> SystemAsync(WebApplicationFactory<Program>? host = null)
    {
        host ??= factory;
        var templates = await host.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);
        return (editor, await editor.CreateSystemAsync(templates.System));
    }
}
