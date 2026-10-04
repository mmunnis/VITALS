using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;

namespace Vitals.Api.Tests.Support;

/// <summary>
/// A browser-like client over HTTPS: it keeps cookies and, like Angular, copies the XSRF-TOKEN cookie into the
/// X-XSRF-TOKEN header of every unsafe request (unless <see cref="SendXsrfHeader"/> is off).
/// </summary>
public sealed class ApiSession
{
    public static readonly Uri BaseAddress = new("https://localhost");

    public ApiSession(WebApplicationFactory<Program> factory)
    {
        Client = factory.CreateDefaultClient(BaseAddress, new XsrfHeaderHandler(this), new CookieContainerHandler(Cookies));
    }

    public HttpClient Client { get; }

    public CookieContainer Cookies { get; } = new();

    public bool SendXsrfHeader { get; set; } = true;

    public string? XsrfToken => Cookies.GetCookies(BaseAddress)["XSRF-TOKEN"]?.Value;

    /// <summary>A session that has fetched its antiforgery token, as the client does at startup.</summary>
    public static async Task<ApiSession> StartAsync(WebApplicationFactory<Program> factory)
    {
        var session = new ApiSession(factory);
        Assert.Equal(HttpStatusCode.NoContent, (await session.Client.GetAsync("/api/v1/auth/antiforgery")).StatusCode);
        return session;
    }

    /// <summary>A started session, signed in.</summary>
    public static async Task<ApiSession> SignInAsync(WebApplicationFactory<Program> factory, string userName, string password)
    {
        var session = await StartAsync(factory);
        var response = await session.LoginAsync(userName, password);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return session;
    }

    public static Task<ApiSession> AdminAsync(WebApplicationFactory<Program> factory) => SignInAsync(factory, "admin", VitalsApiFactory.AdminPassword);

    /// <summary>A signed-in session of a new user who holds <paramref name="role"/>.</summary>
    public static async Task<ApiSession> WithRoleAsync(WebApplicationFactory<Program> factory, string role)
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName(role.ToLowerInvariant()), role);
        return await SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);
    }

    public Task<HttpResponseMessage> LoginAsync(string userName, string password) =>
        Client.PostAsJsonAsync("/api/v1/auth/login", new { userName, password });

    private sealed class XsrfHeaderHandler(ApiSession session) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var safe = request.Method == HttpMethod.Get || request.Method == HttpMethod.Head || request.Method == HttpMethod.Options;
            if (!safe && session.SendXsrfHeader && session.XsrfToken is { } token)
            {
                request.Headers.Add("X-XSRF-TOKEN", token);
            }

            return base.SendAsync(request, cancellationToken);
        }
    }
}
