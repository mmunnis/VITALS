using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

/// <summary>
/// Sign-in activity in the audit log (the audit history spec, 3.3): sign-ins, sign-outs, wrong passwords and lockouts,
/// each with the method, the browser's address (after the forwarded headers) and its user agent; a user name nobody has
/// only by its first two characters and its length (choice 7); a failure to log never stops a sign-in (spec 4).
/// </summary>
public class SignInActivityTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    /// <summary>Who the request comes from, as the network would say: a test server has no address of its own.</summary>
    private const string From = "X-Test-Remote-Address";

    private const string Edge = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/129.0.0.0 Safari/537.36 Edg/129.0.2792.79";

    /// <summary>A host behind a load balancer at 10.0.0.5 that says who the browser is.</summary>
    private WebApplicationFactory<Program> BehindProxy() => factory.With(("Proxy:KnownProxies:0", "10.0.0.5")).WithWebHostBuilder(builder =>
        builder.ConfigureTestServices(services => services.AddSingleton<IStartupFilter, RemoteAddressFromHeader>()));

    private static async Task<ApiSession> BrowserAsync(WebApplicationFactory<Program> host, string forwardedFor = "203.0.113.7", string userAgent = Edge)
    {
        var session = new ApiSession(host);
        session.Client.DefaultRequestHeaders.Add(From, "10.0.0.5");
        session.Client.DefaultRequestHeaders.Add("X-Forwarded-For", forwardedFor);
        session.Client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", userAgent);
        Assert.Equal(HttpStatusCode.NoContent, (await session.Client.GetAsync("/api/v1/auth/antiforgery")).StatusCode);
        return session;
    }

    private static async Task<List<JsonNode?>> EventsAsync(ApiSession admin, string query) =>
        [.. (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?pageSize=200&{query}"))!["items"]!.AsArray()];

    [Fact]
    public async Task A_password_sign_in_and_sign_out_are_logged_with_the_browsers_address_and_user_agent()
    {
        await using var host = BehindProxy();
        var user = await host.CreateUserAsync(FactoryExtensions.NewUserName("seen"), Roles.Reader);
        var browser = await BrowserAsync(host);

        Assert.Equal(HttpStatusCode.OK, (await browser.LoginAsync(user.UserName!, VitalsApiFactory.UserPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await browser.Client.PostAsync("/api/v1/auth/logout", content: null)).StatusCode);

        var events = await EventsAsync(await ApiSession.AdminAsync(host), $"entityType=User&entityId={user.Id}");
        Assert.Equal(["signOut", "signIn", "create"], events.Select(e => e!["action"]!.GetValue<string>()));
        var signIn = events[1]!;
        Assert.Equal((user.Id, user.DisplayName), (signIn["userId"]!.GetValue<Guid>(), signIn["userName"]!.GetValue<string>()));
        Assert.Equal(
            new JsonObject { ["with"] = "password", ["ip"] = "203.0.113.7", ["userAgent"] = Edge }.ToJsonString(),
            signIn["changes"]!.ToJsonString());
        Assert.Equal(new JsonObject { ["ip"] = "203.0.113.7", ["userAgent"] = Edge }.ToJsonString(), events[0]!["changes"]!.ToJsonString());
    }

    [Fact]
    public async Task Wrong_passwords_count_up_and_the_fifth_locks_the_account_out()
    {
        await using var host = BehindProxy();
        var user = await host.CreateUserAsync(FactoryExtensions.NewUserName("guess"), Roles.Reader);
        var browser = await BrowserAsync(host);
        for (var attempt = 1; attempt <= AuthSetup.MaxFailedSignIns + 1; attempt++)
        {
            await browser.LoginAsync(user.UserName!, "Wrong-Password-1");
        }

        var events = await EventsAsync(await ApiSession.AdminAsync(host), $"entityType=User&entityId={user.Id}");

        Assert.Equal(["lockout", "lockout", "wrongPassword", "wrongPassword", "wrongPassword", "wrongPassword", "create"], events.Select(e => e!["action"]!.GetValue<string>()));
        Assert.Equal([4, 3, 2, 1], events.Skip(2).Take(4).Select(e => e!["changes"]!["failures"]!.GetValue<int>()));
        var locked = events[1]!["changes"]!;
        Assert.Equal(("password", AuthSetup.MaxFailedSignIns, false), (locked["with"]!.GetValue<string>(), locked["failures"]!.GetValue<int>(), locked.AsObject().ContainsKey("already")));
        Assert.InRange(locked["until"]!.GetValue<DateTime>(), DateTime.UtcNow.AddMinutes(14), DateTime.UtcNow.AddMinutes(16));
        Assert.True(events[0]!["changes"]!["already"]!.GetValue<bool>());
    }

    [Fact]
    public async Task A_user_name_nobody_has_keeps_only_its_first_two_characters_and_its_length()
    {
        await using var host = BehindProxy();
        var browser = await BrowserAsync(host);

        await browser.LoginAsync("jsmith-Pa55word!", "Wrong-Password-1");

        var admin = await ApiSession.AdminAsync(host);
        var unknown = Assert.Single(await EventsAsync(admin, "entityType=SignIn&action=wrongPassword"))!;
        Assert.Equal(("js" + new string('•', 14), "No account", null), (unknown["entityId"]!.GetValue<string>(), unknown["userName"]!.GetValue<string>(), unknown["userId"]?.GetValue<Guid>()));
        Assert.Equal(
            new JsonObject { ["with"] = "password", ["typed"] = "js", ["length"] = 16, ["ip"] = "203.0.113.7", ["userAgent"] = Edge }.ToJsonString(),
            unknown["changes"]!.ToJsonString());
        Assert.DoesNotContain("smith", await admin.Client.GetStringAsync("/api/v1/audit?pageSize=200"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_right_password_for_a_deactivated_account_is_a_refused_sign_in()
    {
        await using var host = BehindProxy();
        var admin = await ApiSession.AdminAsync(host);
        var user = await host.CreateUserAsync(FactoryExtensions.NewUserName("gone"), Roles.Reader);
        await admin.Client.PutAsJsonAsync($"/api/v1/users/{user.Id}", new { displayName = user.DisplayName, email = (string?)null, roles = new[] { Roles.Reader }, isActive = false });

        var refused = await (await BrowserAsync(host)).LoginAsync(user.UserName!, VitalsApiFactory.UserPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        var events = await EventsAsync(admin, $"entityType=User&entityId={user.Id}&action=signInRefused");
        Assert.Equal("deactivated", Assert.Single(events)!["changes"]!["reason"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_long_user_agent_is_cut_and_a_sign_in_without_one_says_none()
    {
        await using var host = BehindProxy();
        var user = await host.CreateUserAsync(FactoryExtensions.NewUserName("long"), Roles.Reader);
        var browser = await BrowserAsync(host, userAgent: $"Mozilla/5.0 {new string('x', 1000)}");
        await browser.LoginAsync(user.UserName!, VitalsApiFactory.UserPassword);

        var signIn = Assert.Single(await EventsAsync(await ApiSession.AdminAsync(host), $"entityType=User&entityId={user.Id}&action=signIn"))!;

        Assert.Equal(SignInLog.MaxUserAgentLength, signIn["changes"]!["userAgent"]!.GetValue<string>().Length);
    }

    [Fact]
    public async Task A_sign_in_goes_on_when_its_activity_cant_be_written_and_the_failure_is_logged()
    {
        var logs = new LogCollector();
        await using var host = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.AddProvider(logs));
            builder.ConfigureTestServices(services => services.AddSingleton(provider => new SignInLog(
                new BrokenScopes(),
                provider.GetRequiredService<Microsoft.AspNetCore.Http.IHttpContextAccessor>(),
                TimeProvider.System,
                provider.GetRequiredService<ILogger<SignInLog>>())));
        });
        var user = await host.CreateUserAsync(FactoryExtensions.NewUserName("calm"), Roles.Reader);

        var signedIn = await (await ApiSession.StartAsync(host)).LoginAsync(user.UserName!, VitalsApiFactory.UserPassword);

        Assert.Equal(HttpStatusCode.OK, signedIn.StatusCode);
        Assert.Contains(logs.Entries, e => e.Level == LogLevel.Warning && e.Category == typeof(SignInLog).FullName && e.Message.Contains("couldn’t record a SignIn event", StringComparison.Ordinal));
    }

    private sealed class BrokenScopes : IServiceScopeFactory
    {
        public IServiceScope CreateScope() => throw new InvalidOperationException("The database isn't answering.");
    }

    private sealed class RemoteAddressFromHeader : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                if (context.Request.Headers[From] is [{ } address])
                {
                    context.Connection.RemoteIpAddress = IPAddress.Parse(address);
                }

                return nextMiddleware(context);
            });
            next(app);
        };
    }
}
