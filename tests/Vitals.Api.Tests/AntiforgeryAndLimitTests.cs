using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class AntiforgeryAndLimitTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task Every_unsafe_method_without_a_token_is_refused_by_the_filter(string method)
    {
        var result = await RunFilterAsync(method);

        Assert.False(result.NextCalled);
        Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<ProblemHttpResult>(result.Result).StatusCode);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("HEAD")]
    [InlineData("OPTIONS")]
    [InlineData("TRACE")]
    public async Task Safe_methods_pass_the_filter_without_a_token(string method)
    {
        var result = await RunFilterAsync(method);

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

    [Fact]
    public async Task An_administrator_cannot_create_a_user_without_the_token()
    {
        var admin = await ApiSession.AdminAsync(factory);
        admin.SendXsrfHeader = false;
        var userName = FactoryExtensions.NewUserName("noxsrf");

        var response = await admin.Client.PostAsJsonAsync("/api/v1/users", new { userName, displayName = "No Token", password = VitalsApiFactory.UserPassword, roles = new[] { "Reader" } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(AntiforgeryFilter.Title, (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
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

    private async Task<(bool NextCalled, object? Result)> RunFilterAsync(string method)
    {
        using var scope = factory.Services.CreateScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Method = method;
        context.Request.Scheme = "https";
        var filter = new AntiforgeryFilter(scope.ServiceProvider.GetRequiredService<IAntiforgery>());
        var nextCalled = false;

        var result = await filter.InvokeAsync(EndpointFilterInvocationContext.Create(context), _ =>
        {
            nextCalled = true;
            return ValueTask.FromResult<object?>(null);
        });

        return (nextCalled, result);
    }

    private static List<string> SetCookies(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values) ? values.ToList() : [];

    private static string CookieValue(List<string> cookies, string name) =>
        cookies.Last(c => c.StartsWith(name + "=", StringComparison.Ordinal)).Split(';')[0][(name.Length + 1)..];

    private sealed record UsersPage(List<UserItem> Items);

    private sealed record UserItem(string UserName);
}
