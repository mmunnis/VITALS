using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Vitals.Api.Http;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class RequestLimitTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task A_body_over_the_limit_is_refused_with_413()
    {
        var admin = await ApiSession.AdminAsync(factory.With(("Api:Limits:MaxRequestBodyBytes", "2048")));

        var small = await admin.Client.PutAsync("/api/v1/me/preferences", Json($$"""{"note":"{{new string('x', 1000)}}"}"""));
        var large = await admin.Client.PutAsync("/api/v1/me/preferences", Json($$"""{"note":"{{new string('x', 3000)}}"}"""));

        Assert.Equal(HttpStatusCode.OK, small.StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, large.StatusCode);
        Assert.Equal("The request is larger than the limit of 2 KB.", (await large.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
    }

    [Fact]
    public void The_default_body_limit_is_4_MB()
    {
        Assert.Equal(4 * 1024 * 1024, factory.Services.GetRequiredService<IOptions<ApiLimitsOptions>>().Value.MaxRequestBodyBytes);
    }

    [Fact]
    public async Task Too_many_changes_in_a_window_are_refused_with_429_but_reads_continue()
    {
        var admin = await ApiSession.AdminAsync(factory.With(("Api:Limits:UnsafeRequestsPerWindow", "3")));

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await admin.Client.PutAsync("/api/v1/me/preferences", Json("""{"theme":"dark"}"""))).StatusCode);
        }

        var refused = await admin.Client.PutAsync("/api/v1/me/preferences", Json("""{"theme":"dark"}"""));

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.True(refused.Headers.Contains("Retry-After"));
        Assert.Equal(RequestLimits.TooManyTitle, (await refused.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.GetAsync("/api/v1/me/preferences")).StatusCode);
    }

    [Fact]
    public async Task A_client_that_accepts_only_text_still_gets_the_413_status()
    {
        var admin = await ApiSession.AdminAsync(factory.With(("Api:Limits:MaxRequestBodyBytes", "2048")));
        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/v1/me/preferences") { Content = Json($$"""{"note":"{{new string('x', 3000)}}"}""") };
        request.Headers.Accept.ParseAdd("text/plain");

        var response = await admin.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    public async Task A_client_that_accepts_only_text_still_gets_the_429_status()
    {
        var admin = await ApiSession.AdminAsync(factory.With(("Api:Limits:UnsafeRequestsPerWindow", "1")));
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.PutAsync("/api/v1/me/preferences", Json("{}"))).StatusCode);
        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/v1/me/preferences") { Content = Json("{}") };
        request.Headers.Accept.ParseAdd("text/plain");

        var response = await admin.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.True(response.Headers.Contains("Retry-After"));
    }

    [Fact]
    public void The_size_in_the_413_message_does_not_depend_on_the_culture()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");

            Assert.Equal("The request is larger than the limit of 4,096 KB.", RequestLimits.TooLargeTitle(4 * 1024 * 1024));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void Limits_below_their_minimum_stop_startup()
    {
        var error = Assert.Throws<OptionsValidationException>(() => factory.With(("Api:Limits:WindowSeconds", "0")).CreateClient());

        Assert.Contains("Api:Limits:WindowSeconds must be at least 1.", error.Message, StringComparison.Ordinal);
    }

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");
}
