using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UglyToad.PdfPig;
using Vitals.Api.Auth;
using Vitals.Api.Endpoints;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;
using Vitals.Core.Export;
using Vitals.Data;
using Vitals.Data.Seeding;
using Vitals.Export;
using Vitals.Export.Json;

namespace Vitals.Api.Tests;

/// <summary>The sample data, seeded once for the export tests (Harbor HR, SQLCLUS01 and the rest).</summary>
public sealed class SampleDataFactory : IDisposable
{
    private readonly VitalsApiFactory _factory = new();

    public SampleDataFactory()
    {
        Seeded = _factory.With(
            (StartupWork.ReferenceDataKey, "true"),
            (SampleDataSeeder.EnabledKey, "true"),
            (StartupWork.SampleDataOutsideDevelopmentKey, "true"));
    }

    public WebApplicationFactory<Program> Seeded { get; }

    public Task<Guid> IdAsync(string name) => IdAsync(Seeded, name);

    /// <summary>A record's id in <paramref name="host"/>'s own database.</summary>
    public static async Task<Guid> IdAsync(WebApplicationFactory<Program> host, string name)
    {
        using var scope = host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().Records.Where(r => r.Name == name).Select(r => r.Id).SingleAsync();
    }

    public void Dispose()
    {
        Seeded.Dispose();
        _factory.Dispose();
    }
}

/// <summary>POST records/{id}/export and GET exports/schema/v1 (sub-project 3 spec 4, 5, 6).</summary>
public class ExportEndpointsTests(SampleDataFactory samples) : IClassFixture<SampleDataFactory>
{
    private static string Today => DateTime.UtcNow.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private async Task<HttpResponseMessage> ExportAsync(ApiSession session, string record, object body) =>
        await session.Client.PostAsJsonAsync($"/api/v1/records/{await samples.IdAsync(record)}/export", body);

    [Fact]
    public async Task A_reader_exports_harbor_hr_as_one_html_file_with_a_safe_name_that_no_cache_keeps()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);

        var response = await ExportAsync(reader, SampleData.HarborHr, new { format = "html" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal($"Harbor-HR-{Today}.html", response.Content.Headers.ContentDisposition.FileNameStar);
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("<h1 id=\"doc-title\">Harbor HR</h1>", html, StringComparison.Ordinal);
        Assert.Contains($"content=\"{Vitals.Export.Html.HtmlRenderer.ContentSecurityPolicy}\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Markdown_with_attachments_is_a_zip_and_json_is_the_v1_envelope()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);

        var markdown = await ExportAsync(reader, SampleData.HarborHr, new { format = "md" });
        var json = await ExportAsync(reader, SampleData.HarborHr, new { format = "JSON", includeComponents = false, includeKnowledge = false, includeAttachments = false });

        Assert.Equal(("application/zip", $"Harbor-HR-{Today}.zip"), (markdown.Content.Headers.ContentType!.MediaType, markdown.Content.Headers.ContentDisposition!.FileNameStar));
        using var zip = new ZipArchive(await markdown.Content.ReadAsStreamAsync());
        Assert.Contains(zip.Entries, e => e.FullName == "attachments/harbor-architecture.png");
        var envelope = (await json.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.Equal(("application/json", "vitals.export/v1"), (json.Content.Headers.ContentType!.MediaType, envelope["schema"]!.GetValue<string>()));
        Assert.False(envelope.ContainsKey("components"));
        Assert.False(envelope["options"]!["includeKnowledge"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Pdf_and_word_files_come_as_attachments_named_for_the_record()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);

        var pdf = await ExportAsync(reader, SampleData.HarborHr, new { format = "pdf" });
        var word = await ExportAsync(reader, SampleData.HarborHr, new { format = "docx", includeComponents = false });

        Assert.Equal(("application/pdf", $"Harbor-HR-{Today}.pdf"), (pdf.Content.Headers.ContentType!.MediaType, pdf.Content.Headers.ContentDisposition!.FileNameStar));
        Assert.True(pdf.Headers.CacheControl!.NoStore);
        using (var document = PdfDocument.Open(await pdf.Content.ReadAsByteArrayAsync()))
        {
            Assert.Equal("Harbor HR", document.Information.Title);
            Assert.Contains("01 OVERVIEW", string.Join(" ", document.GetPage(1).GetWords().Select(w => w.Text)), StringComparison.Ordinal);
        }

        Assert.Equal(("application/vnd.openxmlformats-officedocument.wordprocessingml.document", $"Harbor-HR-{Today}.docx"), (word.Content.Headers.ContentType!.MediaType, word.Content.Headers.ContentDisposition!.FileNameStar));
        using var zip = new ZipArchive(await word.Content.ReadAsStreamAsync());
        Assert.Contains(zip.Entries, e => e.FullName == "word/document.xml");
    }

    [Theory]
    [InlineData("html")]
    [InlineData("pdf")]
    [InlineData("docx")]
    [InlineData("md")]
    [InlineData("json")]
    public async Task No_secret_value_reaches_any_format_even_with_sensitive_fields(string format)
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);

        var response = await ExportAsync(admin, SampleData.HarborHr, new { format, includeSensitive = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var texts = format switch
        {
            "md" or "docx" => new ZipArchive(new MemoryStream(bytes)).Entries.Select(e => new StreamReader(e.Open(), Encoding.Latin1).ReadToEnd()).ToList(),
            "pdf" => PdfText(bytes),
            _ => [Encoding.UTF8.GetString(bytes)],
        };
        Assert.All(texts, text => Assert.DoesNotContain(SampleData.SftpSecretValue, text, StringComparison.Ordinal));
        Assert.Contains(texts, text => text.Contains("svc_harbor_sftp", StringComparison.Ordinal) || text.Contains("svc\\_harbor\\_sftp", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Each_export_is_in_the_audit_log_with_its_format_options_and_file_name()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        var cluster = await samples.IdAsync(SampleData.SqlClus01);

        await ExportAsync(reader, SampleData.SqlClus01, new { format = "md", includeAttachments = false, includeSensitive = true });

        var events = (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?action=export&recordId={cluster}"))!["items"]!.AsArray();
        var exported = Assert.Single(events)!;
        Assert.Equal(("System", "export"), (exported["entityType"]!.GetValue<string>(), exported["action"]!.GetValue<string>()));
        Assert.Equal(
            $$"""{"format":"md","fileName":"SQLCLUS01-{{Today}}.md","includeComponents":true,"includeKnowledge":true,"includeAttachments":false,"includeSensitive":true}""",
            exported["changes"]!.ToJsonString());
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"format":"rtf"}""")]
    [InlineData("""{"format":" "}""")]
    public async Task A_missing_or_unknown_format_is_a_400_at_format(string body)
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);

        var response = await reader.Client.PostAsync($"/api/v1/records/{await samples.IdAsync(SampleData.HarborHr)}/export", RecordApi.RawJson(body));

        Assert.Equal(["Choose a format: html, pdf, docx, md, json."], (await response.ErrorsAsync())["format"]);
    }

    [Fact]
    public async Task An_unknown_option_is_a_400_at_its_name()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);

        var response = await reader.Client.PostAsync($"/api/v1/records/{await samples.IdAsync(SampleData.HarborHr)}/export", RecordApi.RawJson("""{"format":"html","includeSecretValues":true}"""));

        Assert.Equal([ExportEndpoints.UnknownOptionMessage], (await response.ErrorsAsync())["includeSecretValues"]);
    }

    [Fact]
    public async Task An_unknown_record_is_a_404()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);

        var response = await reader.Client.PostAsJsonAsync($"/api/v1/records/{Guid.CreateVersion7()}/export", new { format = "html" });

        Assert.Equal("This system or component does not exist.", await response.ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task An_export_needs_the_antiforgery_token()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        reader.SendXsrfHeader = false;

        var response = await ExportAsync(reader, SampleData.HarborHr, new { format = "html" });

        Assert.Equal(AntiforgeryMiddleware.Title, await response.ProblemTitleAsync(HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task A_file_that_cannot_be_made_says_to_try_again_and_is_not_audited()
    {
        using var failing = samples.Seeded.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton<IExportRenderer, FailingRenderer>()));
        var reader = await ApiSession.WithRoleAsync(failing, Roles.Reader);
        var admin = await ApiSession.AdminAsync(failing);

        var permit = await SampleDataFactory.IdAsync(failing, SampleData.PermitPortal);

        var response = await reader.Client.PostAsJsonAsync($"/api/v1/records/{permit}/export", new { format = "html" });

        Assert.Equal(ExportEndpoints.RenderFailedTitle, await response.ProblemTitleAsync(HttpStatusCode.InternalServerError));
        var events = (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?action=export&recordId={permit}"))!["items"]!.AsArray();
        Assert.Empty(events);
    }

    [Fact]
    public async Task The_json_schema_is_published_for_anyone_signed_in()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        var anonymous = await ApiSession.StartAsync(samples.Seeded);

        var response = await reader.Client.GetAsync("/api/v1/exports/schema/v1");

        Assert.Equal("application/schema+json", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(JsonExporter.Schema, await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.Client.GetAsync("/api/v1/exports/schema/v1")).StatusCode);
    }

    /// <summary>A PDF's words, page by page (PdfPig).</summary>
    private static List<string> PdfText(byte[] bytes)
    {
        using var document = PdfDocument.Open(bytes);
        return [.. document.GetPages().Select(p => string.Join(" ", p.GetWords().Select(w => w.Text)))];
    }

    private sealed class FailingRenderer : IExportRenderer
    {
        public RenderedExport Render(ExportBundle bundle, ExportTheme theme) => throw new InvalidOperationException("The renderer broke.");
    }
}
