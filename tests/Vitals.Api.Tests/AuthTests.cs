using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Core;
using Vitals.Api.Endpoints;
using Vitals.Api.Tests.Support;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests;

public class AuthTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task The_antiforgery_endpoint_sets_a_script_readable_token_cookie()
    {
        var response = await new ApiSession(factory).Client.GetAsync("/api/v1/auth/antiforgery");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var cookies = response.Headers.GetValues("Set-Cookie").ToList();
        var token = Assert.Single(cookies, c => c.StartsWith("XSRF-TOKEN=", StringComparison.Ordinal));
        Assert.DoesNotContain("httponly", token, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", token, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", token, StringComparison.OrdinalIgnoreCase);
        var cookieToken = Assert.Single(cookies, c => c.StartsWith("VITALS.Antiforgery=", StringComparison.Ordinal));
        Assert.Contains("httponly", cookieToken, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Login_without_an_antiforgery_token_is_refused()
    {
        var withoutCookie = await new ApiSession(factory).LoginAsync("admin", VitalsApiFactory.AdminPassword);
        var session = await ApiSession.StartAsync(factory);
        session.SendXsrfHeader = false;
        var withoutHeader = await session.LoginAsync("admin", VitalsApiFactory.AdminPassword);

        foreach (var response in new[] { withoutCookie, withoutHeader })
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(AntiforgeryMiddleware.Title, (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
        }
    }

    [Fact]
    public async Task The_seeded_administrator_signs_in_and_reads_who_they_are()
    {
        var session = await ApiSession.StartAsync(factory);

        var login = await session.LoginAsync("admin", VitalsApiFactory.AdminPassword);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var authCookie = Assert.Single(login.Headers.GetValues("Set-Cookie"), c => c.StartsWith("VITALS.Auth=", StringComparison.Ordinal));
        Assert.Contains("httponly", authCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", authCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", authCookie, StringComparison.OrdinalIgnoreCase);
        var me = await session.Client.GetFromJsonAsync<MeResponse>("/api/v1/me");
        Assert.Equal("admin", me!.UserName);
        Assert.Equal("Administrator", me.DisplayName);
        Assert.Equal([Roles.Reader, Roles.Editor, Roles.Administrator], me.Roles);
        var fromLogin = await login.Content.ReadFromJsonAsync<MeResponse>();
        Assert.Equal(me.Id, fromLogin!.Id);
        Assert.Equal(me.Roles, fromLogin.Roles);
    }

    [Fact]
    public async Task User_names_ignore_case_and_surrounding_spaces()
    {
        var session = await ApiSession.StartAsync(factory);

        Assert.Equal(HttpStatusCode.OK, (await session.LoginAsync("  ADMIN ", VitalsApiFactory.AdminPassword)).StatusCode);
    }

    [Theory]
    [InlineData("admin", "wrong-password")]
    [InlineData("nobody", VitalsApiFactory.AdminPassword)]
    [InlineData("", "")]
    public async Task A_wrong_user_name_or_password_is_refused(string userName, string password)
    {
        var session = await ApiSession.StartAsync(factory);

        var response = await session.LoginAsync(userName, password);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(AuthEndpoints.IncorrectTitle, (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
    }

    [Fact]
    public async Task Five_failed_sign_ins_lock_the_account_for_15_minutes()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("locked"), Roles.Reader);
        var session = await ApiSession.StartAsync(factory);

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            Assert.Equal(AuthEndpoints.IncorrectTitle, await TitleAsync(await session.LoginAsync(user.UserName!, "wrong-password")));
        }

        Assert.Equal(AuthEndpoints.LockedOutTitle, await TitleAsync(await session.LoginAsync(user.UserName!, "wrong-password")));
        Assert.Equal(AuthEndpoints.LockedOutTitle, await TitleAsync(await session.LoginAsync(user.UserName!, VitalsApiFactory.UserPassword)));

        using var scope = factory.Services.CreateScope();
        var stored = await scope.ServiceProvider.GetRequiredService<UserManager<VitalsUser>>().FindByIdAsync(user.Id.ToString());
        var remaining = stored!.LockoutEnd!.Value - DateTimeOffset.UtcNow;
        Assert.InRange(remaining, TimeSpan.FromMinutes(14), TimeSpan.FromMinutes(15));
    }

    [Fact]
    public async Task A_deactivated_user_cannot_sign_in()
    {
        var user = await DeactivatedUserAsync();
        var session = await ApiSession.StartAsync(factory);

        Assert.Equal(AuthEndpoints.InactiveTitle, await TitleAsync(await session.LoginAsync(user.UserName!, VitalsApiFactory.UserPassword)));
        Assert.Equal(AuthEndpoints.IncorrectTitle, await TitleAsync(await session.LoginAsync(user.UserName!, "wrong-password")));
    }

    [Fact]
    public async Task Failed_sign_ins_lock_a_deactivated_account_too()
    {
        var user = await DeactivatedUserAsync();
        var session = await ApiSession.StartAsync(factory);

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            Assert.Equal(AuthEndpoints.IncorrectTitle, await TitleAsync(await session.LoginAsync(user.UserName!, "wrong-password")));
        }

        Assert.Equal(AuthEndpoints.LockedOutTitle, await TitleAsync(await session.LoginAsync(user.UserName!, "wrong-password")));
        Assert.Equal(AuthEndpoints.LockedOutTitle, await TitleAsync(await session.LoginAsync(user.UserName!, VitalsApiFactory.UserPassword)));
    }

    [Fact]
    public async Task Logout_ends_the_session()
    {
        var session = await ApiSession.AdminAsync(factory);

        var logout = await session.Client.PostAsync("/api/v1/auth/logout", content: null);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await session.Client.GetAsync("/api/v1/me")).StatusCode);
    }

    [Fact]
    public async Task Signing_out_ends_every_session_of_the_user()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("twice"), Roles.Reader);
        var laptop = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);
        var phone = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);

        Assert.Equal(HttpStatusCode.NoContent, (await laptop.Client.PostAsync("/api/v1/auth/logout", content: null)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.Client.GetAsync("/api/v1/me")).StatusCode);
    }

    [Fact]
    public async Task Login_and_logout_responses_carry_a_token_for_the_new_identity()
    {
        var session = await ApiSession.StartAsync(factory);
        var anonymousToken = session.XsrfToken;

        Assert.Equal(HttpStatusCode.OK, (await session.LoginAsync("admin", VitalsApiFactory.AdminPassword)).StatusCode);
        var signedInToken = session.XsrfToken;
        Assert.NotEqual(anonymousToken, signedInToken);

        // The token issued before sign-in belongs to the anonymous user and no longer counts.
        using (var stale = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout"))
        {
            session.SendXsrfHeader = false;
            stale.Headers.Add("X-XSRF-TOKEN", anonymousToken);
            Assert.Equal(HttpStatusCode.BadRequest, (await session.Client.SendAsync(stale)).StatusCode);
            session.SendXsrfHeader = true;
        }

        Assert.Equal(HttpStatusCode.NoContent, (await session.Client.PostAsync("/api/v1/auth/logout", content: null)).StatusCode);
        Assert.NotEqual(signedInToken, session.XsrfToken);
        Assert.Equal(HttpStatusCode.OK, (await session.LoginAsync("admin", VitalsApiFactory.AdminPassword)).StatusCode);
    }

    [Fact]
    public async Task A_sign_in_is_recorded_on_the_account_and_as_sign_in_activity()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("seen"), Roles.Reader);
        var admin = await ApiSession.AdminAsync(factory);
        var before = await admin.Client.GetFromJsonAsync<UserSummary>($"/api/v1/users/{user.Id}", VitalsJson.Options);
        var refused = await (await ApiSession.StartAsync(factory)).LoginAsync(user.UserName!, "wrong-password");
        var afterRefused = await admin.Client.GetFromJsonAsync<UserSummary>($"/api/v1/users/{user.Id}", VitalsJson.Options);
        var started = DateTime.UtcNow;

        await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);

        var after = await admin.Client.GetFromJsonAsync<UserSummary>($"/api/v1/users/{user.Id}", VitalsJson.Options);
        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        Assert.Null(before!.LastSignInAt);
        Assert.Null(afterRefused!.LastSignInAt);
        Assert.InRange(after!.LastSignInAt!.Value, started.AddSeconds(-1), DateTime.UtcNow.AddSeconds(1));
        var audit = await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?entityType=User&entityId={user.Id}");
        Assert.Equal(["signIn", "wrongPassword", "create"], audit!["items"]!.AsArray().Select(e => (string?)e!["action"]));
    }

    [Fact]
    public async Task Me_says_the_accounts_email_address()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("mailed"), Roles.Reader);
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<VitalsUser>>();
            var stored = await users.FindByIdAsync(user.Id.ToString());
            stored!.Email = "Grace.Liu@riverton.example";
            Assert.True((await users.UpdateAsync(stored)).Succeeded);
        }

        var session = await ApiSession.StartAsync(factory);
        var login = await session.LoginAsync(user.UserName!, VitalsApiFactory.UserPassword);

        Assert.Equal("Grace.Liu@riverton.example", (await login.Content.ReadFromJsonAsync<MeResponse>())!.Email);
        Assert.Equal("Grace.Liu@riverton.example", (await session.Client.GetFromJsonAsync<MeResponse>("/api/v1/me"))!.Email);
        Assert.Null((await (await ApiSession.AdminAsync(factory)).Client.GetFromJsonAsync<MeResponse>("/api/v1/me"))!.Email);
    }

    [Fact]
    public async Task Me_needs_a_signed_in_user()
    {
        var response = await new ApiSession(factory).Client.GetAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.False(response.Headers.Contains("Location"));
    }

    private async Task<VitalsUser> DeactivatedUserAsync()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("inactive"), Roles.Reader);
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<VitalsUser>>();
        var stored = await users.FindByIdAsync(user.Id.ToString());
        stored!.IsActive = false;
        Assert.True((await users.UpdateAsync(stored)).Succeeded);
        return stored;
    }

    private static async Task<string?> TitleAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title;
    }
}
