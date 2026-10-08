using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

/// <summary>
/// Spec 6: outside Development the API requires HTTPS (a redirect for plain HTTP, HSTS over HTTPS); Development stays on
/// plain HTTP, because the Angular dev server's proxy talks to it that way. The redirect needs to know the HTTPS port,
/// which a real host learns from its addresses and a test host from <c>https_port</c>.
/// </summary>
public class HttpsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private static readonly Uri Plain = new("http://vitals.example");
    private static readonly Uri Secure = new("https://vitals.example");

    private WebApplicationFactory<Program> Host(string environment) => factory.WithWebHostBuilder(builder =>
    {
        builder.UseEnvironment(environment);
        builder.UseSetting("ConnectionStrings:Vitals", DatabaseSetup.InMemoryConnectionString());
        builder.UseSetting("https_port", "443");
    });

    private static HttpClient ClientFor(WebApplicationFactory<Program> host, Uri address) =>
        host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = address });

    [Fact]
    public async Task Outside_development_plain_http_is_sent_to_https()
    {
        var response = await ClientFor(Host("Testing"), Plain).GetAsync("/api/v1/field-types?x=1");

        Assert.Equal(HttpStatusCode.TemporaryRedirect, response.StatusCode);
        Assert.Equal("https://vitals.example/api/v1/field-types?x=1", response.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData("/api/v1/health")]
    [InlineData("/api/v1/health/ready")]
    public async Task Outside_development_a_load_balancers_probe_over_plain_http_gets_its_answer_not_a_redirect(string path)
    {
        var response = await ClientFor(Host("Testing"), Plain).GetAsync(path);

        Assert.NotEqual(HttpStatusCode.TemporaryRedirect, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task Outside_development_https_responses_carry_hsts()
    {
        var response = await ClientFor(Host("Testing"), Secure).GetAsync("/api/v1/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.Contains("Strict-Transport-Security"));
    }

    [Fact]
    public async Task Development_stays_on_plain_http()
    {
        var response = await ClientFor(Host("Development"), Plain).GetAsync("/api/v1/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.False(response.Headers.Contains("Strict-Transport-Security"));
    }
}
