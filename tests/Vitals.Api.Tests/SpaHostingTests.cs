using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Vitals.Api.Hosting;
using Vitals.Api.Http;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

/// <summary>A published client: index.html and a script in a wwwroot of the test's own.</summary>
public sealed class SpaHostingTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>, IDisposable
{
    private const string IndexHtml = "<!doctype html><html><head><title>VITALS</title></head><body><app-root></app-root><script src=\"main-ABCD1234.js\" type=\"module\"></script></body></html>";

    private readonly string _webRoot = CreateWebRoot();

    public void Dispose() => Directory.Delete(_webRoot, recursive: true);

    private static string CreateWebRoot()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-wwwroot-{Guid.CreateVersion7():N}");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, SpaHosting.IndexFile), IndexHtml);
        File.WriteAllText(Path.Combine(folder, "main-ABCD1234.js"), "console.log('VITALS');");
        File.WriteAllText(Path.Combine(folder, "favicon.svg"), "<svg xmlns=\"http://www.w3.org/2000/svg\"/>");
        File.WriteAllText(Path.Combine(folder, "logo-DARKMODE.svg"), "<svg xmlns=\"http://www.w3.org/2000/svg\"/>");
        Directory.CreateDirectory(Path.Combine(folder, "media"));
        File.WriteAllText(Path.Combine(folder, "media", "public-sans-latin-400-normal-AB12CD34.woff2"), "font");
        return folder;
    }

    private WebApplicationFactory<Program> Published() => factory.WithWebHostBuilder(builder => builder.UseWebRoot(_webRoot));

    private HttpClient Client() => new ApiSession(Published()).Client;

    /// <summary>With the API reference open to everyone, so the reserved paths are refused by the app's own rules, not by the reference's gate.</summary>
    private HttpClient OpenReferenceClient() => new ApiSession(Published().With(("Api:PublishReference", "Everyone"))).Client;

    [Theory]
    [InlineData("/")]
    [InlineData("/sign-in")]
    [InlineData("/systems/0199b1a0-0000-7000-8000-000000000001")]
    [InlineData("/apis")]
    public async Task The_app_answers_its_own_routes_with_index_html(string path)
    {
        var response = await Client().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(IndexHtml, await response.Content.ReadAsStringAsync());
        Assert.Equal("no-cache", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task The_apps_files_are_served()
    {
        var script = await Client().GetAsync("/main-ABCD1234.js");
        var icon = await Client().GetAsync("/favicon.svg");

        Assert.Equal((HttpStatusCode.OK, "text/javascript"), (script.StatusCode, script.Content.Headers.ContentType?.MediaType));
        Assert.Equal("public, max-age=31536000, immutable", script.Headers.CacheControl?.ToString());
        Assert.Equal(HttpStatusCode.OK, icon.StatusCode);
        Assert.Null(icon.Headers.CacheControl);
    }

    [Fact]
    public async Task Only_the_builds_own_outputs_are_cached_for_a_year()
    {
        var handNamed = await Client().GetAsync("/logo-DARKMODE.svg");
        var font = await Client().GetAsync("/media/public-sans-latin-400-normal-AB12CD34.woff2");

        Assert.Equal(HttpStatusCode.OK, handNamed.StatusCode);
        Assert.Null(handNamed.Headers.CacheControl);
        Assert.Equal("public, max-age=31536000, immutable", font.Headers.CacheControl?.ToString());
    }

    [Theory]
    [InlineData("index.html", "no-cache")]
    [InlineData("export-preview.css", "no-cache")]
    [InlineData("main-NMDA75MU.js", "public, max-age=31536000, immutable")]
    [InlineData("styles-62Z5FNFM.css", "public, max-age=31536000, immutable")]
    [InlineData("chunk-ABCD1234.js", "public, max-age=31536000, immutable")]
    [InlineData("polyfills-ABCD1234.js", "public, max-age=31536000, immutable")]
    [InlineData("media/public-sans-latin-400-normal-AB12CD34.woff2", "public, max-age=31536000, immutable")]
    [InlineData("logo-DARKMODE.svg", null)]
    [InlineData("public-sans-latin-400-normal-AB12CD34.woff2", null)]
    [InlineData("media/logo.svg", null)]
    [InlineData("favicon.svg", null)]
    [InlineData("main.js", null)]
    public void Hashed_files_are_cached_for_a_year_and_index_html_never(string fileName, string? cacheControl) =>
        Assert.Equal(cacheControl, SpaHosting.CacheControlFor(fileName));

    [Fact]
    public async Task Only_reads_get_the_app()
    {
        var response = await Client().PostAsync("/sign-in", content: null);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    [Fact]
    public async Task Head_gets_the_app_without_a_body()
    {
        var response = await Client().SendAsync(new HttpRequestMessage(HttpMethod.Head, "/systems/42"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("no-cache", response.Headers.CacheControl?.ToString());
        Assert.Empty(await response.Content.ReadAsByteArrayAsync());
    }

    /// <summary>Run with the reference open to everyone: the reserved list itself must refuse them, not the reference's gate.</summary>
    [Theory]
    [InlineData("/api/v1/nope")]
    [InlineData("/api/v2/systems")]
    [InlineData("/api")]
    [InlineData("/API/v1/nope")]
    [InlineData("/openapi/v2.json")]
    [InlineData("/scalar/a/b")]
    [InlineData("//api/v1/nope")]
    [InlineData("/api./v1/x")]
    [InlineData("/api;x/v1/x")]
    [InlineData("/%61pi/v1/nope")]
    [InlineData("/openapi./v2.json")]
    [InlineData("/scalar;x/a/b")]
    public async Task The_api_and_its_reference_keep_their_404s(string path)
    {
        var response = await OpenReferenceClient().GetAsync(Absolute(path));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.NotEqual("text/html", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("/api%2Fv1%2Fhealth")]
    [InlineData("/%5Capi/v1/x")]
    [InlineData("/%5capi/v1/x")]
    [InlineData("/systems%2F42")]
    public async Task Paths_with_an_encoded_slash_or_backslash_are_never_the_app(string path)
    {
        var response = await OpenReferenceClient().GetAsync(Absolute(path));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.NotEqual("text/html", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task An_unknown_openapi_document_is_a_problem_details_404_for_everyone_but_administrators()
    {
        var response = await Client().GetAsync("/openapi/v2.json");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task The_api_reference_still_works_beside_the_client()
    {
        var response = await OpenReferenceClient().GetAsync("/scalar/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(SecurityHeaders.ReferencePolicy, Header(response, "Content-Security-Policy"));
    }

    [Fact]
    public async Task An_unknown_api_route_is_still_a_problem_details_404()
    {
        var response = await Client().GetAsync("/api/v1/nope");

        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task A_missing_file_is_404_not_the_app()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Client().GetAsync("/main-MISSING.js")).StatusCode);
    }

    [Fact]
    public async Task Without_a_published_client_nothing_is_served()
    {
        var response = await new ApiSession(factory).Client.GetAsync("/systems");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task A_wwwroot_without_index_html_serves_nothing()
    {
        var empty = Path.Combine(Path.GetTempPath(), $"vitals-test-wwwroot-{Guid.CreateVersion7():N}");
        Directory.CreateDirectory(empty);
        try
        {
            File.WriteAllText(Path.Combine(empty, "favicon.svg"), "<svg xmlns=\"http://www.w3.org/2000/svg\"/>");
            var client = new ApiSession(factory.WithWebHostBuilder(builder => builder.UseWebRoot(empty))).Client;

            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/systems")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/favicon.svg")).StatusCode);
        }
        finally
        {
            Directory.Delete(empty, recursive: true);
        }
    }

    [Theory]
    [InlineData("/api")]
    [InlineData("/API/v1/systems")]
    [InlineData("openapi/v1.json")]
    [InlineData("/scalar")]
    [InlineData("//api/v1/nope")]
    [InlineData("/api./v1/x")]
    [InlineData("/api;x/v1/x")]
    [InlineData("/api.;x/v1/x")]
    [InlineData("/openapi../v1.json")]
    [InlineData("/\\api/v1/x")]
    public void Reserved_paths_are_recognised(string path) => Assert.True(RequestPaths.IsReserved(path));

    [Theory]
    [InlineData("/api%2Fv1%2Fhealth", true)]
    [InlineData("/%5Capi/v1/x", true)]
    [InlineData("/%5capi/v1/x", true)]
    [InlineData("/systems%2f42", true)]
    [InlineData("/systems/42?next=%2Fapi", false)]
    [InlineData("/systems/42", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Escaped_slashes_and_backslashes_in_the_path_are_found(string? target, bool found) =>
        Assert.Equal(found, RequestPaths.HasEncodedSeparator(target));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/apis")]
    [InlineData("systems/api")]
    [InlineData("/api.x/v1")]
    [InlineData("/scalars")]
    public void Other_paths_belong_to_the_app(string? path) => Assert.False(RequestPaths.IsReserved(path));

    [Fact]
    public async Task The_app_may_only_run_its_own_scripts()
    {
        var response = await Client().GetAsync("/systems");

        Assert.Equal(SecurityHeaders.AppPolicy, Header(response, "Content-Security-Policy"));
        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
        Assert.Equal("DENY", Header(response, "X-Frame-Options"));
        Assert.Equal("same-origin", Header(response, "Referrer-Policy"));
        Assert.Equal("same-origin", Header(response, "Cross-Origin-Opener-Policy"));
        Assert.Equal(SecurityHeaders.PermissionsPolicy, Header(response, "Permissions-Policy"));
    }

    /// <summary>A path as the request target, even when it starts with two slashes (which a relative URI would read as a host).</summary>
    private static Uri Absolute(string path) => new($"https://localhost{path}");

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(", ", values) : null;
}
