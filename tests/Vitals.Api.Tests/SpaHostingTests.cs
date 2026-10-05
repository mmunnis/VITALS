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
        return folder;
    }

    private WebApplicationFactory<Program> Published() => factory.WithWebHostBuilder(builder => builder.UseWebRoot(_webRoot));

    private HttpClient Client() => new ApiSession(Published()).Client;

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

    [Theory]
    [InlineData("index.html", "no-cache")]
    [InlineData("main-NMDA75MU.js", "public, max-age=31536000, immutable")]
    [InlineData("styles-62Z5FNFM.css", "public, max-age=31536000, immutable")]
    [InlineData("public-sans-latin-400-normal-AB12CD34.woff2", "public, max-age=31536000, immutable")]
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

    [Theory]
    [InlineData("/api/v1/nope")]
    [InlineData("/api/v2/systems")]
    [InlineData("/api")]
    [InlineData("/API/v1/nope")]
    [InlineData("/openapi/v2.json")]
    [InlineData("/scalar/nope")]
    public async Task The_api_and_its_reference_keep_their_404s(string path)
    {
        var response = await Client().GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.NotEqual("text/html", response.Content.Headers.ContentType?.MediaType);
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

    [Theory]
    [InlineData("/api")]
    [InlineData("/API/v1/systems")]
    [InlineData("openapi/v1.json")]
    [InlineData("/scalar")]
    public void Reserved_paths_are_recognised(string path) => Assert.True(SpaHosting.IsReserved(path));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/apis")]
    [InlineData("systems/api")]
    public void Other_paths_belong_to_the_app(string? path) => Assert.False(SpaHosting.IsReserved(path));

    [Fact]
    public async Task The_app_may_only_run_its_own_scripts()
    {
        var response = await Client().GetAsync("/systems");

        Assert.Equal(SecurityHeaders.AppPolicy, Header(response, "Content-Security-Policy"));
        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
        Assert.Equal("DENY", Header(response, "X-Frame-Options"));
        Assert.Equal("same-origin", Header(response, "Referrer-Policy"));
    }

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(", ", values) : null;
}
