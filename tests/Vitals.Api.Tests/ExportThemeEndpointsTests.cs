using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using UglyToad.PdfPig;
using Vitals.Api.Auth;
using Vitals.Api.Endpoints;
using Vitals.Api.Tests.Support;
using Vitals.Data.Seeding;

namespace Vitals.Api.Tests;

/// <summary>GET and PUT settings/export-theme, and its logo (sub-project 3 spec 3c, 4, 6): every export uses the stored theme.</summary>
public class ExportThemeEndpointsTests(SampleDataFactory samples) : IClassFixture<SampleDataFactory>
{
    /// <summary>A 48 × 16 PNG: a navy block and two bars.</summary>
    private static readonly byte[] Logo = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAADAAAAAQCAIAAADfzGvmAAAALklEQVR42mMQd8gjCf2nMWAYddCogwbSQaTqJQYNLweNpqHRNDSahkYdNBwdBAAjEcbM4FA2JQAAAABJRU5ErkJggg==");

    private static readonly JsonObject Riverton = new()
    {
        ["organizationName"] = "Riverton County IT",
        ["accent"] = "#17406E",
        ["headingFont"] = "Barlow Condensed",
        ["bodyFont"] = "Public Sans",
        ["footerLine"] = "Riverton County IT · Internal use",
        ["paper"] = "a4",
    };

    private static MultipartFormDataContent Form(string fileName, byte[] content)
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = MediaTypeHeaderValue.Parse("application/octet-stream");
        return new MultipartFormDataContent { { file, "file", fileName } };
    }

    /// <summary>A PNG's signature and a header that says it is <paramref name="width"/> × <paramref name="height"/> pixels.</summary>
    private static byte[] PngHeader(int width, int height)
    {
        var bytes = new byte[33];
        Logo.AsSpan(0, 16).CopyTo(bytes);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(16), (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(20), (uint)height);
        bytes[24] = 8;
        return bytes;
    }

    private static async Task<JsonObject> ThemeAsync(ApiSession session) => (await session.Client.GetFromJsonAsync<JsonObject>("/api/v1/settings/export-theme"))!;

    private static async Task<HttpResponseMessage> SaveAsync(ApiSession session, JsonObject theme)
    {
        var body = theme.DeepClone().AsObject();
        body["expectedVersion"] = (await ThemeAsync(session))["version"]!.GetValue<long>();
        return await session.Client.PutAsJsonAsync("/api/v1/settings/export-theme", body);
    }

    [Fact]
    public async Task Readers_read_the_theme_and_only_administrators_change_it()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        var editor = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Editor);

        var theme = await ThemeAsync(reader);

        Assert.Equal(["organizationName", "logo", "accent", "headingFont", "bodyFont", "footerLine", "paper", "version"], theme.Select(p => p.Key));
        Assert.Equal(HttpStatusCode.Forbidden, (await SaveAsync(editor, Riverton)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.PutAsync("/api/v1/settings/export-theme/logo", Form("riverton.png", Logo))).StatusCode);
    }

    [Theory]
    [InlineData("accent", "#F2A900", "White text on #F2A900 is 2.0:1. It needs 4.5:1 or more; pick a darker colour.")]
    [InlineData("accent", "#111B27; } body { display: none }", "Use # and six hex digits, for example #1D4E89.")]
    [InlineData("headingFont", "Comic Sans MS", "Choose Barlow Condensed or Public Sans.")]
    [InlineData("paper", "legal", "Choose letter or a4.")]
    [InlineData("organizationName", "Riverton\nCounty", "Use one line of plain text, without line breaks or invisible characters.")]
    public async Task A_theme_that_breaks_a_rule_is_a_400_at_its_field(string field, string value, string message)
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        var theme = Riverton.DeepClone().AsObject();
        theme[field] = value;

        var response = await SaveAsync(admin, theme);

        Assert.Equal([message], (await response.ErrorsAsync())[field]);
    }

    [Fact]
    public async Task A_save_from_an_old_version_is_a_409_with_the_current_version()
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        var version = (await ThemeAsync(admin))["version"]!.GetValue<long>();
        var body = Riverton.DeepClone().AsObject();
        body["expectedVersion"] = version;
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.PutAsJsonAsync("/api/v1/settings/export-theme", body)).StatusCode);

        var stale = await admin.Client.PutAsJsonAsync("/api/v1/settings/export-theme", body);

        Assert.Equal(version + 1, (await stale.ProblemAsync(HttpStatusCode.Conflict))["currentVersion"]!.GetValue<long>());
    }

    [Fact]
    public async Task A_logo_is_uploaded_saved_with_the_theme_and_served_inline()
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        Assert.Equal(HttpStatusCode.OK, (await SaveAsync(admin, Riverton)).StatusCode);

        var uploaded = await admin.Client.PutAsync("/api/v1/settings/export-theme/logo", Form("riverton-county-logo.png", Logo));

        Assert.Equal(HttpStatusCode.OK, uploaded.StatusCode);
        var logo = await uploaded.JsonAsync();
        Assert.Equal(("riverton-county-logo.png", "image/png", (long)Logo.Length), (logo["fileName"]!.GetValue<string>(), logo["contentType"]!.GetValue<string>(), logo["sizeBytes"]!.GetValue<long>()));
        Assert.Equal(HttpStatusCode.NotFound, (await reader.Client.GetAsync("/api/v1/settings/export-theme/logo")).StatusCode);

        var theme = Riverton.DeepClone().AsObject();
        theme["logoId"] = logo.Id();
        var saved = await (await SaveAsync(admin, theme)).JsonAsync();

        Assert.Equal(logo.Id(), saved["logo"]!.Id());
        var image = await reader.Client.GetAsync("/api/v1/settings/export-theme/logo");
        Assert.Equal(Logo, await image.Content.ReadAsByteArrayAsync());
        Assert.Equal(("image/png", "inline"), (image.Content.Headers.ContentType!.MediaType, image.Content.Headers.ContentDisposition!.DispositionType));
        Assert.Equal("nosniff", Assert.Single(image.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal(AttachmentEndpoints.ContentSecurityPolicy, Assert.Single(image.Headers.GetValues("Content-Security-Policy")));
        Assert.Equal("same-origin", Assert.Single(image.Headers.GetValues("Cross-Origin-Resource-Policy")));
        Assert.True(image.Headers.CacheControl!.NoStore);
    }

    [Fact]
    public async Task A_logo_upload_is_the_file_and_nothing_else()
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        using var form = Form("riverton.png", Logo);
        for (var i = 0; i < 20; i++)
        {
            form.Add(new StringContent("x"), $"extra{i}");
        }

        var response = await admin.Client.PutAsync("/api/v1/settings/export-theme/logo", form);

        Assert.Equal([AttachmentEndpoints.ExtraValuesMessage], (await response.ErrorsAsync())["file"]);
    }

    [Theory]
    [InlineData("riverton-logo.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" onload=\"alert(1)\"/>", "riverton-logo.svg is an SVG, and exports never embed SVG. Save it as a PNG (about 600 px wide) and upload that.")]
    [InlineData("riverton.png", "<html><body>not a png</body></html>", "riverton.png's content isn't a PNG image.")]
    public async Task Only_a_png_or_jpeg_is_a_logo(string fileName, string content, string message)
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);

        var response = await admin.Client.PutAsync("/api/v1/settings/export-theme/logo", Form(fileName, Encoding.UTF8.GetBytes(content)));

        Assert.Equal([message], (await response.ErrorsAsync())["file"]);
    }

    [Fact]
    public async Task A_logo_over_2000_pixels_a_side_or_1_mb_is_refused()
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);

        var wide = await admin.Client.PutAsync("/api/v1/settings/export-theme/logo", Form("riverton.png", PngHeader(9000, 200)));
        var large = await admin.Client.PutAsync("/api/v1/settings/export-theme/logo", Form("riverton.png", [.. Logo, .. new byte[1024 * 1024]]));
        var huge = await admin.Client.PutAsync("/api/v1/settings/export-theme/logo", Form("riverton.png", [.. Logo, .. new byte[2 * 1024 * 1024]]));

        Assert.Equal(["The logo is 9,000 × 200 pixels; it can be up to 2,000 a side. Save a smaller copy, about 600 px wide, and upload that."], (await wide.ErrorsAsync())["file"]);
        Assert.Equal([ExportThemeEndpoints.LogoTooLargeTitle], (await large.ErrorsAsync())["file"]);
        Assert.Equal(ExportThemeEndpoints.LogoTooLargeTitle, await huge.ProblemTitleAsync(HttpStatusCode.RequestEntityTooLarge));
    }

    [Fact]
    public async Task Html_pdf_and_word_exports_are_made_in_the_stored_theme()
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        var logo = await (await admin.Client.PutAsync("/api/v1/settings/export-theme/logo", Form("riverton-county-logo.png", Logo))).JsonAsync();
        var theme = Riverton.DeepClone().AsObject();
        theme["logoId"] = logo.Id();
        theme["headingFont"] = "Public Sans";
        Assert.Equal(HttpStatusCode.OK, (await SaveAsync(admin, theme)).StatusCode);
        var harbor = await samples.IdAsync(SampleData.HarborHr);

        var html = await (await admin.Client.PostAsJsonAsync($"/api/v1/records/{harbor}/export", new { format = "html" })).Content.ReadAsStringAsync();
        var pdf = await (await admin.Client.PostAsJsonAsync($"/api/v1/records/{harbor}/export", new { format = "pdf" })).Content.ReadAsByteArrayAsync();
        var word = await (await admin.Client.PostAsJsonAsync($"/api/v1/records/{harbor}/export", new { format = "docx" })).Content.ReadAsByteArrayAsync();

        Assert.Contains(".doc { --d-accent: #17406E; --d-on-accent: #FFFFFF; --d-f-head: \"Public Sans\"", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"d-org__name\">Riverton County IT</span>", html, StringComparison.Ordinal);
        Assert.Contains($"<img src=\"data:image/png;base64,{Convert.ToBase64String(Logo)}\" alt=\"\">", html, StringComparison.Ordinal);
        Assert.Contains("size: A4;", html, StringComparison.Ordinal);
        using (var document = PdfDocument.Open(pdf))
        {
            var page = document.GetPage(1);
            Assert.Equal((595, 842), ((int)Math.Round(page.Width), (int)Math.Round(page.Height)));
            var words = string.Join(" ", page.GetWords().Select(w => w.Text));
            Assert.Contains("RIVERTON COUNTY IT", words, StringComparison.Ordinal);
            Assert.Contains("Riverton County IT · Internal use", words, StringComparison.Ordinal);
            Assert.NotEmpty(page.GetImages());
        }

        using var zip = new ZipArchive(new MemoryStream(word));
        string Part(string name) => new StreamReader(zip.GetEntry(name)!.Open()).ReadToEnd();
        Assert.Contains("<w:pgSz w:w=\"11906\" w:h=\"16838\" />", Part("word/document.xml"), StringComparison.Ordinal);
        Assert.Contains("<ap:Company>Riverton County IT</ap:Company>", Part("docProps/app.xml"), StringComparison.Ordinal);
        Assert.Contains("name=\"Logo\"", Part("word/document.xml"), StringComparison.Ordinal);
    }
}
