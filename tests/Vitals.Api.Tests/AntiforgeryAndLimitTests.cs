using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Hosting;
using Vitals.Api.Http;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class AntiforgeryAndLimitTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public void The_stale_token_title_is_the_clients_contract()
    {
        // The client fetches a fresh token and retries when a 400 carries exactly this title
        // (client/src/app/auth/antiforgery-retry.interceptor.ts, ANTIFORGERY_TITLE). Change both together.
        Assert.Equal(
            "The antiforgery token is missing or out of date. Fetch GET /api/v1/auth/antiforgery and try again.",
            AntiforgeryMiddleware.Title);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task Every_unsafe_method_without_a_token_is_refused_by_the_middleware(string method)
    {
        var result = await RunMiddlewareAsync(method);

        Assert.False(result.NextCalled);
        Assert.Equal(StatusCodes.Status400BadRequest, result.StatusCode);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("HEAD")]
    [InlineData("OPTIONS")]
    [InlineData("TRACE")]
    public async Task Safe_methods_pass_the_middleware_without_a_token(string method)
    {
        var result = await RunMiddlewareAsync(method);

        Assert.True(result.NextCalled);
    }

    [Fact]
    public async Task A_request_that_is_not_for_an_api_endpoint_is_not_checked()
    {
        var result = await RunMiddlewareAsync("POST", apiEndpoint: false);

        Assert.True(result.NextCalled);
    }

    [Fact]
    public async Task A_token_issued_to_another_session_is_refused()
    {
        var first = await ApiSession.AdminAsync(factory);
        var second = await ApiSession.AdminAsync(factory);
        second.SendXsrfHeader = false;

        using var foreign = new HttpRequestMessage(HttpMethod.Put, "/api/v1/me/preferences") { Content = JsonContent.Create(new { theme = "dark" }) };
        foreign.Headers.Add("X-XSRF-TOKEN", first.XsrfToken);
        using var own = new HttpRequestMessage(HttpMethod.Put, "/api/v1/me/preferences") { Content = JsonContent.Create(new { theme = "dark" }) };
        own.Headers.Add("X-XSRF-TOKEN", second.XsrfToken);

        Assert.Equal(HttpStatusCode.BadRequest, (await second.Client.SendAsync(foreign)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await second.Client.SendAsync(own)).StatusCode);
    }

    [Theory]
    [InlineData("POST", "/api/v1/systems")]
    [InlineData("PUT", "/api/v1/lookups/SystemType")]
    [InlineData("POST", "/api/v1/auth/login")]
    public async Task A_missing_token_is_refused_before_the_body_is_read(string method, string path)
    {
        var admin = await ApiSession.AdminAsync(factory);
        admin.SendXsrfHeader = false;
        using var request = new HttpRequestMessage(new HttpMethod(method), path) { Content = RecordApi.RawJson("{}") };

        var response = await admin.Client.SendAsync(request);

        Assert.Equal(AntiforgeryMiddleware.Title, await response.ProblemTitleAsync(HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task A_missing_token_and_a_body_that_is_not_json_is_the_antiforgery_400()
    {
        var admin = await ApiSession.AdminAsync(factory);
        admin.SendXsrfHeader = false;
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/systems") { Content = RecordApi.RawJson("{ not json") };

        var response = await admin.Client.SendAsync(request);

        Assert.Equal(AntiforgeryMiddleware.Title, await response.ProblemTitleAsync(HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task An_administrator_cannot_create_a_user_without_the_token()
    {
        var admin = await ApiSession.AdminAsync(factory);
        admin.SendXsrfHeader = false;
        var userName = FactoryExtensions.NewUserName("noxsrf");

        var response = await admin.Client.PostAsJsonAsync("/api/v1/users", new { userName, displayName = "No Token", password = VitalsApiFactory.UserPassword, roles = new[] { "Reader" } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(AntiforgeryMiddleware.Title, (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
        admin.SendXsrfHeader = true;
        var users = await admin.Client.GetFromJsonAsync<UsersPage>("/api/v1/users?pageSize=200");
        Assert.DoesNotContain(users!.Items, u => u.UserName == userName);
    }

    [Fact]
    public async Task In_development_the_cookies_are_not_secure_so_plain_http_works()
    {
        var development = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:Vitals", DatabaseSetup.InMemoryConnectionString());
        });
        using var client = development.CreateDefaultClient(new Uri("http://localhost"));

        var token = await client.GetAsync("/api/v1/auth/antiforgery");
        var cookies = SetCookies(token);
        var headerToken = CookieValue(cookies, "XSRF-TOKEN");
        using var login = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login") { Content = JsonContent.Create(new { userName = "admin", password = VitalsApiFactory.AdminPassword }) };
        login.Headers.Add("Cookie", string.Join("; ", cookies.Select(c => c.Split(';')[0])));
        login.Headers.Add("X-XSRF-TOKEN", headerToken);
        var signedIn = await client.SendAsync(login);
        cookies.AddRange(SetCookies(signedIn));

        Assert.Equal(HttpStatusCode.OK, signedIn.StatusCode);
        foreach (var name in new[] { "XSRF-TOKEN", "VITALS.Antiforgery", "VITALS.Auth" })
        {
            var cookie = cookies.Last(c => c.StartsWith(name + "=", StringComparison.Ordinal));
            Assert.DoesNotContain("secure", cookie.Split(';').Select(part => part.Trim()), StringComparer.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Anonymous_requests_are_limited_by_address_not_by_session()
    {
        var limited = factory.With(("Api:Limits:UnsafeRequestsPerWindow", "2"));
        var first = await ApiSession.StartAsync(limited);
        var second = await ApiSession.StartAsync(limited);

        Assert.Equal(HttpStatusCode.Unauthorized, (await first.LoginAsync("nobody", "Wrong-Password-1!")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await first.LoginAsync("nobody", "Wrong-Password-1!")).StatusCode);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await second.LoginAsync("nobody", "Wrong-Password-1!")).StatusCode);
    }

    [Fact]
    public async Task Reads_and_health_are_never_rate_limited()
    {
        var limited = factory.With(("Api:Limits:UnsafeRequestsPerWindow", "1"));
        var session = await ApiSession.StartAsync(limited);

        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await session.Client.GetAsync("/api/v1/health")).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await session.Client.GetAsync("/api/v1/auth/antiforgery")).StatusCode);
        }

        // None of those used the single change this window allows.
        Assert.Equal(HttpStatusCode.OK, (await session.LoginAsync("admin", VitalsApiFactory.AdminPassword)).StatusCode);
        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await session.Client.GetAsync("/api/v1/me")).StatusCode);
        }
    }

    private async Task<(bool NextCalled, int StatusCode)> RunMiddlewareAsync(string method, bool apiEndpoint = true)
    {
        using var scope = factory.Services.CreateScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Method = method;
        context.Request.Scheme = "https";
        context.Response.Body = new MemoryStream();
        if (apiEndpoint)
        {
            context.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new VitalsApiEndpoint()), "api"));
        }

        var nextCalled = false;
        var middleware = new AntiforgeryMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(context, scope.ServiceProvider.GetRequiredService<IAntiforgery>());

        return (nextCalled, context.Response.StatusCode);
    }

    private static List<string> SetCookies(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values) ? values.ToList() : [];

    private static string CookieValue(List<string> cookies, string name) =>
        cookies.Last(c => c.StartsWith(name + "=", StringComparison.Ordinal)).Split(';')[0][(name.Length + 1)..];

    private sealed record UsersPage(List<UserItem> Items);

    private sealed record UserItem(string UserName);
}
