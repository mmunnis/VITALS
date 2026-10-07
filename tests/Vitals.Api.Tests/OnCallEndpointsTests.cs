using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using UglyToad.PdfPig;
using Vitals.Api.Auth;
using Vitals.Api.Endpoints;
using Vitals.Api.Tests.Support;
using Vitals.Core.Export;
using Vitals.Data.Seeding;
using Vitals.Export;
using Vitals.Export.OnCall;

namespace Vitals.Api.Tests;

/// <summary>POST records/{id}/export/on-call (sub-project 3 spec 3c, 4, 5, 6).</summary>
public class OnCallEndpointsTests(SampleDataFactory samples) : IClassFixture<SampleDataFactory>
{
    private static string Today => DateTime.UtcNow.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private async Task<HttpResponseMessage> OnCallAsync(ApiSession session, string record, object body) =>
        await session.Client.PostAsJsonAsync($"/api/v1/records/{await samples.IdAsync(record)}/export/on-call", body);

    [Fact]
    public async Task A_reader_downloads_harbor_hrs_on_call_summary_as_one_pdf_page()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);

        var response = await OnCallAsync(reader, SampleData.HarborHr, new { format = "pdf" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(("application/pdf", "attachment", $"Harbor-HR-on-call-{Today}.pdf"), (response.Content.Headers.ContentType!.MediaType, response.Content.Headers.ContentDisposition!.DispositionType, response.Content.Headers.ContentDisposition.FileNameStar));
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        using var pdf = PdfDocument.Open(await response.Content.ReadAsByteArrayAsync());
        Assert.Equal(1, pdf.NumberOfPages);
        Assert.Contains("WHO TO CALL", string.Join(" ", pdf.GetPage(1).GetWords().Select(w => w.Text)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("html", "text/html", "html")]
    [InlineData("docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "docx")]
    [InlineData("MD", "text/markdown", "md")]
    public async Task It_comes_as_html_word_and_markdown_too(string format, string contentType, string extension)
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);

        var response = await OnCallAsync(reader, SampleData.SqlClus01, new { format });

        Assert.Equal((contentType, $"SQLCLUS01-on-call-{Today}.{extension}"), (response.Content.Headers.ContentType!.MediaType, response.Content.Headers.ContentDisposition!.FileNameStar));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"format":"json"}""")]
    [InlineData("""{"format":"rtf"}""")]
    public async Task Json_or_a_missing_or_unknown_format_is_a_400_at_format(string body)
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);

        var response = await reader.Client.PostAsync($"/api/v1/records/{await samples.IdAsync(SampleData.HarborHr)}/export/on-call", RecordApi.RawJson(body));

        Assert.Equal(["Choose a format: html, pdf, docx, md."], (await response.ErrorsAsync())["format"]);
    }

    [Fact]
    public async Task An_unknown_option_is_a_400_at_its_name_and_an_unknown_record_a_404()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);

        var option = await reader.Client.PostAsync($"/api/v1/records/{await samples.IdAsync(SampleData.HarborHr)}/export/on-call", RecordApi.RawJson("""{"format":"pdf","includeSensitive":true}"""));
        var missing = await reader.Client.PostAsJsonAsync($"/api/v1/records/{Guid.CreateVersion7()}/export/on-call", new { format = "pdf" });

        Assert.Equal([ExportEndpoints.OnCallUnknownOptionMessage], (await option.ErrorsAsync())["includeSensitive"]);
        Assert.Equal("This system or component does not exist.", await missing.ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Theory]
    [InlineData("html")]
    [InlineData("pdf")]
    [InlineData("docx")]
    [InlineData("md")]
    public async Task No_secret_value_reaches_an_on_call_summary(string format)
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);

        var response = await OnCallAsync(admin, SampleData.PayrollExportFeed, new { format });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        List<string> texts = format switch
        {
            "docx" => [.. new ZipArchive(new MemoryStream(bytes)).Entries.Select(e => new StreamReader(e.Open(), Encoding.Latin1).ReadToEnd())],
            "pdf" => [.. PdfDocument.Open(bytes).GetPages().Select(p => string.Join(" ", p.GetWords().Select(w => w.Text)))],
            _ => [Encoding.UTF8.GetString(bytes)],
        };
        Assert.All(texts, text => Assert.DoesNotContain(SampleData.SftpSecretValue, text, StringComparison.Ordinal));
        Assert.Contains(texts, text => text.Contains("svc_harbor_sftp", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Each_summary_is_in_the_audit_log_and_made_in_the_stored_theme()
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        var version = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/settings/export-theme"))!["version"]!.GetValue<long>();
        var saved = await admin.Client.PutAsJsonAsync("/api/v1/settings/export-theme", new { organizationName = "Riverton County IT", accent = "#1D4E89", headingFont = "Barlow Condensed", bodyFont = "Public Sans", paper = "a4", expectedVersion = version });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var database = await samples.IdAsync(SampleData.PayrollDatabase);

        var html = await (await OnCallAsync(admin, SampleData.PayrollDatabase, new { format = "html" })).Content.ReadAsStringAsync();

        Assert.Contains("<span class=\"d-org__name\">Riverton County IT</span>", html, StringComparison.Ordinal);
        Assert.Contains("--d-accent: #1D4E89;", html, StringComparison.Ordinal);
        var events = (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?action=export&recordId={database}"))!["items"]!.AsArray();
        var exported = Assert.Single(events)!;
        Assert.Equal(("Component", "export"), (exported["entityType"]!.GetValue<string>(), exported["action"]!.GetValue<string>()));
        Assert.Equal($$"""{"summary":"on-call","format":"html","fileName":"Payroll-database-on-call-{{Today}}.html"}""", exported["changes"]!.ToJsonString());
    }

    [Fact]
    public async Task It_needs_the_antiforgery_token()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        reader.SendXsrfHeader = false;

        var response = await OnCallAsync(reader, SampleData.HarborHr, new { format = "pdf" });

        Assert.Equal(AntiforgeryMiddleware.Title, await response.ProblemTitleAsync(HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task A_summary_that_cannot_be_made_says_to_try_again_and_is_not_audited()
    {
        using var failing = samples.Seeded.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton<IOnCallRenderer, FailingRenderer>()));
        var reader = await ApiSession.WithRoleAsync(failing, Roles.Reader);
        var admin = await ApiSession.AdminAsync(failing);
        var permit = await SampleDataFactory.IdAsync(failing, SampleData.PermitPortal);

        var response = await reader.Client.PostAsJsonAsync($"/api/v1/records/{permit}/export/on-call", new { format = "html" });

        Assert.Equal(ExportEndpoints.RenderFailedTitle, await response.ProblemTitleAsync(HttpStatusCode.InternalServerError));
        Assert.Empty((await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?action=export&recordId={permit}"))!["items"]!.AsArray());
    }

    private sealed class FailingRenderer : IOnCallRenderer
    {
        public RenderedExport Render(OnCallSummary summary, ExportTheme theme) => throw new InvalidOperationException("The renderer broke.");
    }
}
