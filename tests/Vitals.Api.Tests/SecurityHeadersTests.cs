using System.Net;
using Vitals.Api.Http;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class SecurityHeadersTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task Api_responses_may_load_nothing()
    {
        var response = await new ApiSession(factory).Client.GetAsync("/api/v1/health");

        Assert.Equal(SecurityHeaders.ApiPolicy, Header(response, "Content-Security-Policy"));
        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
        Assert.Equal("DENY", Header(response, "X-Frame-Options"));
        Assert.Equal("same-origin", Header(response, "Referrer-Policy"));
        Assert.Equal("same-origin", Header(response, "Cross-Origin-Opener-Policy"));
        Assert.Equal("camera=(), microphone=(), geolocation=(), payment=(), usb=()", Header(response, "Permissions-Policy"));
    }

    [Fact]
    public async Task Other_paths_get_the_apps_policy_even_when_they_fail()
    {
        var response = await new ApiSession(factory).Client.GetAsync("/systems");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(SecurityHeaders.AppPolicy, Header(response, "Content-Security-Policy"));
        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
        Assert.Equal("DENY", Header(response, "X-Frame-Options"));
        Assert.Equal("same-origin", Header(response, "Cross-Origin-Opener-Policy"));
        Assert.Equal(SecurityHeaders.PermissionsPolicy, Header(response, "Permissions-Policy"));
    }

    [Theory]
    [InlineData("/scalar/", SecurityHeaders.ReferencePolicy)]
    [InlineData("/openapi/v1.json", SecurityHeaders.ApiPolicy)]
    public async Task The_api_reference_may_run_its_inline_scripts_and_nothing_else(string path, string policy)
    {
        var response = await new ApiSession(factory.With(("Api:PublishReference", "Everyone"))).Client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(policy, Header(response, "Content-Security-Policy"));
        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
    }

    [Theory]
    [InlineData("/", SecurityHeaders.AppPolicy)]
    [InlineData("/systems/42", SecurityHeaders.AppPolicy)]
    [InlineData("/apis", SecurityHeaders.AppPolicy)]
    [InlineData("/api/v1/me", SecurityHeaders.ApiPolicy)]
    [InlineData("/openapi/v1.json", SecurityHeaders.ApiPolicy)]
    [InlineData("/scalar", SecurityHeaders.ReferencePolicy)]
    [InlineData("//api/v1/nope", SecurityHeaders.ApiPolicy)]
    [InlineData("/api./v1/x", SecurityHeaders.ApiPolicy)]
    [InlineData("/api;x/v1/x", SecurityHeaders.ApiPolicy)]
    [InlineData("/\\api/v1/x", SecurityHeaders.ApiPolicy)]
    [InlineData("//openapi/v1.json", SecurityHeaders.ApiPolicy)]
    [InlineData("//scalar/x", SecurityHeaders.ReferencePolicy)]
    [InlineData("/scalar./x", SecurityHeaders.ReferencePolicy)]
    public void Each_path_gets_its_policy(string path, string policy) => Assert.Equal(policy, SecurityHeaders.PolicyFor(path));

    [Fact]
    public void The_apps_policy_runs_no_inline_script_and_cannot_be_framed()
    {
        Assert.Contains("script-src 'self';", SecurityHeaders.AppPolicy, StringComparison.Ordinal);
        Assert.Contains("frame-ancestors 'none'", SecurityHeaders.AppPolicy, StringComparison.Ordinal);
        Assert.Contains("object-src 'none'", SecurityHeaders.AppPolicy, StringComparison.Ordinal);
        Assert.Contains("frame-ancestors 'none'", SecurityHeaders.ReferencePolicy, StringComparison.Ordinal);
        Assert.Contains("connect-src 'self'", SecurityHeaders.ReferencePolicy, StringComparison.Ordinal);
    }

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(", ", values) : null;
}
