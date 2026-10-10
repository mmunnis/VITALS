using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Endpoints;
using Vitals.Api.Tests.Support;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests;

/// <summary>
/// Each mode's password rules (the SSO spec, 3.1, 4 and 5): Hybrid keeps passwords for everyone; SSO only keeps them for
/// active Administrators (break-glass, every use audited), refusing everyone else with one 403 that says nothing about
/// the account; and the lock-out guard lets SSO only in once an Administrator has signed in with Microsoft.
/// </summary>
public sealed class SignInModeTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private readonly FakeEntra _entra = new();

    /// <summary>A host in SSO only: its admin linked to Microsoft (signing in with it first, as the guard asks).</summary>
    private async Task<(WebApplicationFactory<Program> Host, ApiSession Admin)> SsoOnlyAsync()
    {
        var host = factory.WithEntra(_entra);
        var admin = await ApiSession.AdminAsync(host);
        await admin.UseMicrosoftAsync("hybrid");
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<VitalsUser>>();
            var account = (await users.FindByNameAsync("admin"))!;
            account.Email = "marcus.lee@riverton.example";
            Assert.True((await users.UpdateAsync(account)).Succeeded);
        }

        Assert.Equal("/", (await (await ApiSession.StartAsync(host)).MicrosoftSignInAsync(_entra, FakeIdentity.New("marcus.lee@riverton.example"))).Headers.Location!.OriginalString);
        await admin.UseMicrosoftAsync("sso");
        return (host, admin);
    }

    private static async Task<string> RefusedAsync(HttpResponseMessage response) => await response.ProblemTitleAsync(HttpStatusCode.Forbidden);

    [Fact]
    public async Task Hybrid_keeps_passwords_for_everyone_and_says_how_each_signed_in()
    {
        await using var host = factory.WithEntra(_entra);
        await (await ApiSession.AdminAsync(host)).UseMicrosoftAsync("hybrid");
        var reader = await host.CreateUserAsync(FactoryExtensions.NewUserName("reader"), Roles.Reader);

        var signedIn = await (await ApiSession.StartAsync(host)).LoginAsync(reader.UserName!, VitalsApiFactory.UserPassword);
        var wrong = await (await ApiSession.StartAsync(host)).LoginAsync(reader.UserName!, "Wrong-password-1");

        Assert.Equal(HttpStatusCode.OK, signedIn.StatusCode);
        Assert.Equal(AuthEndpoints.IncorrectTitle, await wrong.ProblemTitleAsync(HttpStatusCode.Unauthorized));
        await using var scope = host.Services.CreateAsyncScope();
        Assert.Equal(SignInMethod.Password, (await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().Users.AsNoTracking().SingleAsync(u => u.Id == reader.Id)).LastSignInWith);
    }

    [Fact]
    public async Task Sso_only_refuses_every_other_password_with_the_same_answer()
    {
        var (host, _) = await SsoOnlyAsync();
        var editor = await host.CreateUserAsync(FactoryExtensions.NewUserName("editor"), Roles.Editor);

        var rightPassword = await (await ApiSession.StartAsync(host)).LoginAsync(editor.UserName!, VitalsApiFactory.UserPassword);
        var wrongPassword = await (await ApiSession.StartAsync(host)).LoginAsync(editor.UserName!, "Wrong-password-1");
        var nobody = await (await ApiSession.StartAsync(host)).LoginAsync("nobody-at-all", "Wrong-password-1");
        var adminWrong = await (await ApiSession.StartAsync(host)).LoginAsync("admin", "Wrong-password-1");

        Assert.All(
            [await RefusedAsync(rightPassword), await RefusedAsync(wrongPassword), await RefusedAsync(nobody), await RefusedAsync(adminWrong)],
            title => Assert.Equal(AuthEndpoints.PasswordRefusedTitle, title));
    }

    [Fact]
    public async Task Sso_only_keeps_a_password_for_active_administrators_and_audits_every_use()
    {
        var (host, _) = await SsoOnlyAsync();
        var other = await host.CreateUserAsync(FactoryExtensions.NewUserName("admin"), Roles.Administrator);
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<VitalsUser>>();
            var stored = (await users.FindByIdAsync(other.Id.ToString()))!;
            stored.IsActive = false;
            await users.UpdateAsync(stored);
        }

        var breakGlass = await (await ApiSession.StartAsync(host)).LoginAsync("admin", VitalsApiFactory.AdminPassword);
        var deactivated = await (await ApiSession.StartAsync(host)).LoginAsync(other.UserName!, VitalsApiFactory.UserPassword);

        Assert.Equal(HttpStatusCode.OK, breakGlass.StatusCode);
        Assert.Equal(AuthEndpoints.PasswordRefusedTitle, await RefusedAsync(deactivated));
        await using var check = host.Services.CreateAsyncScope();
        var signIn = await check.ServiceProvider.GetRequiredService<VitalsDbContext>().AuditEvents.AsNoTracking().SingleAsync(e => e.Action == AuditAction.SignIn && e.Changes.Contains("sso"));
        Assert.Equal((AuditEntityTypes.User, "Administrator", """{"with":"password","mode":"sso"}"""), (signIn.EntityType, signIn.UserName, signIn.Changes));
        var refused = await check.ServiceProvider.GetRequiredService<VitalsDbContext>().AuditEvents.AsNoTracking().SingleAsync(e => e.Action == AuditAction.SignInRefused && e.EntityId == other.Id.ToString());
        Assert.Equal("""{"with":"password","reason":"deactivated"}""", refused.Changes);
    }

    [Fact]
    public async Task Break_glass_locks_out_like_any_password_sign_in()
    {
        var (host, _) = await SsoOnlyAsync();

        for (var i = 0; i < AuthSetup.MaxFailedSignIns; i++)
        {
            await (await ApiSession.StartAsync(host)).LoginAsync("admin", "Wrong-password-1");
        }

        var locked = await (await ApiSession.StartAsync(host)).LoginAsync("admin", VitalsApiFactory.AdminPassword);

        Assert.Equal(AuthEndpoints.PasswordRefusedTitle, await RefusedAsync(locked));
    }

    [Fact]
    public async Task Everyone_else_signs_in_with_microsoft_in_sso_only()
    {
        var (host, _) = await SsoOnlyAsync();
        await host.CreateUserWithEmailAsync("dana.whitfield@riverton.example", Roles.Editor);
        var browser = await ApiSession.StartAsync(host);

        var signedIn = await browser.MicrosoftSignInAsync(_entra, FakeIdentity.New("dana.whitfield@riverton.example"), "/systems");
        var options = await browser.Client.GetFromJsonAsync<JsonObject>("/api/v1/auth/sign-in-options");

        Assert.Equal("/systems", signedIn.Headers.Location!.OriginalString);
        Assert.Equal(("sso", true, "Riverton County"), (options!["mode"]!.GetValue<string>(), options["microsoft"]!.GetValue<bool>(), options["tenantName"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Sso_only_from_configuration_has_the_same_rules()
    {
        await using var host = factory.WithEntra(
            _entra,
            ("Auth:Mode", "Sso"), ("Auth:Entra:TenantId", FakeEntra.TenantId), ("Auth:Entra:ClientId", FakeEntra.ClientId), ("Auth:Entra:ClientSecret", FakeEntra.ClientSecret));
        var reader = await host.CreateUserAsync(FactoryExtensions.NewUserName("reader"), Roles.Reader);

        var refused = await (await ApiSession.StartAsync(host)).LoginAsync(reader.UserName!, VitalsApiFactory.UserPassword);
        var admin = await (await ApiSession.StartAsync(host)).LoginAsync("admin", VitalsApiFactory.AdminPassword);

        Assert.Equal(AuthEndpoints.PasswordRefusedTitle, await RefusedAsync(refused));
        Assert.Equal(HttpStatusCode.OK, admin.StatusCode);
    }
}
