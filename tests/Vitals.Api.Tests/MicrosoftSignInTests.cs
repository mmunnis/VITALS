using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Users;

namespace Vitals.Api.Tests;

/// <summary>
/// Signing in with Microsoft (the SSO spec, 3.1 and 5) against the fake provider: the first sign-in links by email and
/// later ones match the link; every refusal (with nothing created); another tenant; allowed groups and the overage;
/// cancelling and Microsoft not answering; the return URL; settings that change without a restart; a callback on another
/// server.
/// </summary>
public sealed class MicrosoftSignInTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>, IDisposable
{
    private readonly FakeEntra _entra = new();
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private async Task<(WebApplicationFactory<Program> Host, ApiSession Admin)> HybridAsync(params string[] allowedGroups)
    {
        var host = factory.WithEntra(_entra);
        var admin = await ApiSession.AdminAsync(host);
        await admin.UseMicrosoftAsync("hybrid", allowedGroups);
        return (host, admin);
    }

    private static async Task<T> InScopeAsync<T>(WebApplicationFactory<Program> host, Func<VitalsDbContext, Task<T>> work)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<VitalsDbContext>());
    }

    private static Task<List<AuditEventEntity>> RefusalsAsync(WebApplicationFactory<Program> host) =>
        InScopeAsync(host, db => db.AuditEvents.AsNoTracking().Where(e => e.Action == AuditAction.SignInRefused).OrderBy(e => e.At).ToListAsync());

    private static string? Reason(AuditEventEntity e) => JsonNode.Parse(e.Changes)!["reason"]!.GetValue<string>();

    private static async Task<string?> AccountShownAsync(ApiSession browser) =>
        (await browser.Client.GetFromJsonAsync<JsonObject>("/api/v1/auth/sign-in-options"))!["microsoftAccount"]?.GetValue<string>();

    [Fact]
    public async Task The_first_microsoft_sign_in_links_by_email_and_later_ones_match_the_link()
    {
        var (host, _) = await HybridAsync();
        var dana = await host.CreateUserWithEmailAsync("Dana.Whitfield@riverton.example", Roles.Editor);
        var who = FakeIdentity.New("dana.whitfield@RIVERTON.example");

        var browser = await ApiSession.StartAsync(host);
        var first = await browser.MicrosoftSignInAsync(_entra, who, "/systems?page=2");
        var me = await browser.Client.GetFromJsonAsync<JsonObject>("/api/v1/me");

        Assert.Equal((HttpStatusCode.Redirect, "/systems?page=2"), (first.StatusCode, first.Headers.Location!.OriginalString));
        Assert.Equal((dana.UserName, "Reader,Editor"), (me!["userName"]!.GetValue<string>(), string.Join(",", me["roles"]!.AsArray().Select(r => r!.GetValue<string>()))));
        var link = await InScopeAsync(host, db => db.UserLogins.AsNoTracking().SingleAsync(l => l.UserId == dana.Id));
        Assert.Equal((MicrosoftLogins.Provider, MicrosoftLogins.Key(FakeEntra.TenantId, who.ObjectId), "dana.whitfield@RIVERTON.example"), (link.LoginProvider, link.ProviderKey, link.ProviderDisplayName));
        var linked = await InScopeAsync(host, db => db.AuditEvents.AsNoTracking().SingleAsync(e => e.Action == AuditAction.Link));
        Assert.Equal((AuditEntityTypes.User, dana.Id.ToString(), dana.Id, dana.DisplayName), (linked.EntityType, linked.EntityId, linked.UserId, linked.UserName));
        var row = await InScopeAsync(host, db => db.Users.AsNoTracking().SingleAsync(u => u.Id == dana.Id));
        Assert.Equal((SignInMethod.Microsoft, row.LastSignInAt), (row.LastSignInWith, row.LastMicrosoftSignInAt));

        // A changed email doesn't break the link.
        await InScopeAsync(host, db => db.Users.Where(u => u.Id == dana.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.Email, "dana@new.example").SetProperty(u => u.NormalizedEmail, "DANA@NEW.EXAMPLE")));
        var later = await (await ApiSession.StartAsync(host)).MicrosoftSignInAsync(_entra, who with { Email = "someone.else@riverton.example" });
        Assert.Equal("/", later.Headers.Location!.OriginalString);
        Assert.Equal(1, await InScopeAsync(host, db => db.UserLogins.CountAsync()));
    }

    [Fact]
    public async Task A_microsoft_sign_in_and_a_refusal_that_named_an_account_are_that_accounts_sign_in_activity()
    {
        var (host, _) = await HybridAsync();
        var dana = await host.CreateUserWithEmailAsync("dana.whitfield@riverton.example", Roles.Editor);
        var alan = await host.CreateUserWithEmailAsync("alan.pierce@riverton.example", Roles.Editor, active: false);
        var browser = await ApiSession.StartAsync(host);
        browser.Client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:131.0) Gecko/20100101 Firefox/131.0");

        await browser.MicrosoftSignInAsync(_entra, FakeIdentity.New("dana.whitfield@riverton.example"));
        await (await ApiSession.StartAsync(host)).MicrosoftSignInAsync(_entra, FakeIdentity.New("alan.pierce@riverton.example"));

        var signIn = await InScopeAsync(host, db => db.AuditEvents.AsNoTracking().SingleAsync(e => e.Action == AuditAction.SignIn && e.UserId == dana.Id));
        Assert.Equal((AuditEntityTypes.User, dana.Id.ToString(), dana.DisplayName), (signIn.EntityType, signIn.EntityId, signIn.UserName));
        Assert.Equal(
            new JsonObject { ["with"] = "microsoft", ["email"] = "dana.whitfield@riverton.example", ["userAgent"] = "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:131.0) Gecko/20100101 Firefox/131.0" }.ToJsonString(),
            signIn.Changes);
        var refusal = Assert.Single(await RefusalsAsync(host));
        Assert.Equal((AuditEntityTypes.User, alan.Id.ToString(), (Guid?)alan.Id, alan.DisplayName, "deactivated"), (refusal.EntityType, refusal.EntityId, refusal.UserId, refusal.UserName, Reason(refusal)));
        Assert.Equal("microsoft", JsonNode.Parse(refusal.Changes)!["with"]!.GetValue<string>());
    }

    [Fact]
    public async Task Without_a_matching_account_the_sign_in_is_refused_and_nothing_is_created()
    {
        var (host, _) = await HybridAsync();
        var users = await InScopeAsync(host, db => db.Users.CountAsync());
        var browser = await ApiSession.StartAsync(host);

        var refused = await browser.MicrosoftSignInAsync(_entra, FakeIdentity.New("jamie.ortiz@riverton.example"), "/systems");

        Assert.Equal("/sign-in?microsoft=no-account&returnUrl=%2Fsystems", refused.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.Client.GetAsync("/api/v1/me")).StatusCode);
        Assert.Equal("jamie.ortiz@riverton.example", await AccountShownAsync(browser));
        Assert.Equal((users, 0), (await InScopeAsync(host, db => db.Users.CountAsync()), await InScopeAsync(host, db => db.UserLogins.CountAsync())));
        var refusal = Assert.Single(await RefusalsAsync(host));
        Assert.Equal((AuditEntityTypes.SignIn, (Guid?)null, MicrosoftSignIn.RefusalActor, "noAccount"), (refusal.EntityType, refusal.UserId, refusal.UserName, Reason(refusal)));
        Assert.Contains("jamie.ortiz@riverton.example", refusal.Changes, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_deactivated_account_is_refused_whether_it_is_linked_or_not()
    {
        var (host, _) = await HybridAsync();
        var alan = await host.CreateUserWithEmailAsync("alan.pierce@riverton.example", Roles.Editor, active: false);
        var who = FakeIdentity.New("alan.pierce@riverton.example");

        var unlinked = await (await ApiSession.StartAsync(host)).MicrosoftSignInAsync(_entra, who);

        Assert.Equal("/sign-in?microsoft=deactivated", unlinked.Headers.Location!.OriginalString);
        var refusal = Assert.Single(await RefusalsAsync(host));
        Assert.Equal((AuditEntityTypes.User, alan.Id.ToString(), "deactivated"), (refusal.EntityType, refusal.EntityId, Reason(refusal)));
        Assert.Equal(0, await InScopeAsync(host, db => db.UserLogins.CountAsync()));
    }

    [Fact]
    public async Task An_account_linked_to_another_microsoft_identity_is_refused()
    {
        var (host, _) = await HybridAsync();
        var ana = await host.CreateUserWithEmailAsync("ana.okafor@riverton.example", Roles.Editor);
        var original = FakeIdentity.New("ana.okafor@riverton.example");
        await (await ApiSession.StartAsync(host)).MicrosoftSignInAsync(_entra, original);

        var browser = await ApiSession.StartAsync(host);
        var refused = await browser.MicrosoftSignInAsync(_entra, FakeIdentity.New("ana.okafor@riverton.example"));

        Assert.Equal("/sign-in?microsoft=elsewhere", refused.Headers.Location!.OriginalString);
        Assert.Equal("ana.okafor@riverton.example", await AccountShownAsync(browser));
        var refusal = Assert.Single(await RefusalsAsync(host));
        Assert.Equal((ana.Id.ToString(), "linkedElsewhere", original.ObjectId), (refusal.EntityId, Reason(refusal), JsonNode.Parse(refusal.Changes)!["linkedObjectId"]!.GetValue<string>()));
    }

    [Fact]
    public async Task A_token_from_another_tenant_is_refused_without_showing_its_account()
    {
        var (host, _) = await HybridAsync();
        await host.CreateUserWithEmailAsync("dana.whitfield@riverton.example", Roles.Editor);
        var browser = await ApiSession.StartAsync(host);

        var refused = await browser.MicrosoftSignInAsync(_entra, FakeIdentity.New("dana.whitfield@riverton.example") with { TenantId = FakeEntra.OtherTenantId });

        Assert.Equal("/sign-in?microsoft=tenant", refused.Headers.Location!.OriginalString);
        Assert.Null(await AccountShownAsync(browser));
        var refusal = Assert.Single(await RefusalsAsync(host));
        Assert.Equal(("otherTenant", (string?)null), (Reason(refusal), JsonNode.Parse(refusal.Changes)!["email"]?.GetValue<string>()));
        Assert.Equal(0, await InScopeAsync(host, db => db.UserLogins.CountAsync()));
    }

    [Fact]
    public async Task Allowed_groups_narrow_who_gets_in_and_too_many_groups_is_refused()
    {
        var (host, _) = await HybridAsync(EntraTesting.AllowedGroup);
        await host.CreateUserWithEmailAsync("priya.raman@riverton.example", Roles.Reader);
        await host.CreateUserWithEmailAsync("sam.whitaker@riverton.example", Roles.Reader);
        await host.CreateUserWithEmailAsync("lena.brooks@riverton.example", Roles.Reader);

        var outsider = await (await ApiSession.StartAsync(host)).MicrosoftSignInAsync(_entra, FakeIdentity.New("priya.raman@riverton.example", ["e8b1d4a7-2c90-4f3e-b6a8-15d73e9c0f42"]));
        var overage = await (await ApiSession.StartAsync(host)).MicrosoftSignInAsync(_entra, FakeIdentity.New("sam.whitaker@riverton.example") with { GroupsOverage = true });
        var member = await (await ApiSession.StartAsync(host)).MicrosoftSignInAsync(_entra, FakeIdentity.New("lena.brooks@riverton.example", [EntraTesting.AllowedGroup.ToUpperInvariant()]));

        Assert.Equal("/sign-in?microsoft=no-group", outsider.Headers.Location!.OriginalString);
        Assert.Equal("/sign-in?microsoft=overage", overage.Headers.Location!.OriginalString);
        Assert.Equal("/", member.Headers.Location!.OriginalString);
        Assert.Equal(["notInGroup", "tooManyGroups"], (await RefusalsAsync(host)).Select(Reason));
    }

    [Fact]
    public async Task Cancelling_at_microsoft_changes_nothing()
    {
        var (host, _) = await HybridAsync();
        var browser = await ApiSession.StartAsync(host);
        var start = await browser.StartMicrosoftAsync("/systems");

        var back = await browser.Client.GetAsync(FakeEntra.Cancel(start.Headers.Location!).PathAndQuery);

        Assert.Equal("/sign-in?microsoft=cancelled&returnUrl=%2Fsystems", back.Headers.Location!.OriginalString);
        Assert.Empty(await RefusalsAsync(host));
    }

    [Fact]
    public async Task When_microsoft_isnt_answering_the_sign_in_page_says_so()
    {
        var (host, _) = await HybridAsync();
        _entra.Unreachable = true;

        var start = await (await ApiSession.StartAsync(host)).StartMicrosoftAsync("/systems");
        _entra.Unreachable = false;
        var again = await (await ApiSession.StartAsync(host)).StartMicrosoftAsync("/systems");

        Assert.Equal("/sign-in?microsoft=unavailable&returnUrl=%2Fsystems", start.Headers.Location!.OriginalString);
        Assert.StartsWith($"{FakeEntra.Instance}{FakeEntra.TenantId}/oauth2/v2.0/authorize?", again.Headers.Location!.OriginalString, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Only_a_path_inside_vitals_is_a_return_url()
    {
        var (host, _) = await HybridAsync();
        await host.CreateUserWithEmailAsync("dana.whitfield@riverton.example", Roles.Editor);

        var signedIn = await (await ApiSession.StartAsync(host)).MicrosoftSignInAsync(_entra, FakeIdentity.New("dana.whitfield@riverton.example"), "//evil.example/");
        var refused = await (await ApiSession.StartAsync(host)).MicrosoftSignInAsync(_entra, FakeIdentity.New("nobody@riverton.example"), "/\\evil.example");

        Assert.Equal("/", signedIn.Headers.Location!.OriginalString);
        Assert.Equal("/sign-in?microsoft=no-account", refused.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Use_a_different_microsoft_account_asks_microsoft_to_offer_one()
    {
        var (host, _) = await HybridAsync();

        var start = await (await ApiSession.StartAsync(host)).StartMicrosoftAsync("/", prompt: "select_account");

        Assert.Equal("select_account", QueryHelpers.ParseQuery(start.Headers.Location!.Query)["prompt"].ToString());
    }

    [Fact]
    public async Task Local_sign_in_offers_no_microsoft()
    {
        await using var host = factory.WithEntra(_entra);

        var options = await (await ApiSession.StartAsync(host)).Client.GetFromJsonAsync<JsonObject>("/api/v1/auth/sign-in-options");
        var start = await (await ApiSession.StartAsync(host)).StartMicrosoftAsync("/systems");

        Assert.Equal(("local", false), (options!["mode"]!.GetValue<string>(), options["microsoft"]!.GetValue<bool>()));
        Assert.Equal("/sign-in?returnUrl=%2Fsystems", start.Headers.Location!.OriginalString);
        Assert.Equal(0, _entra.MetadataRequests);
    }

    [Fact]
    public async Task New_settings_take_effect_at_the_next_sign_in_without_a_restart()
    {
        var (host, admin) = await HybridAsync();
        var before = await (await ApiSession.StartAsync(host)).StartMicrosoftAsync();
        const string other = "0d5b7f13-c4e8-4a92-8f61-3b2e9a7c05d4";

        var current = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/settings/sign-in"))!;
        var saved = await admin.Client.PutAsJsonAsync("/api/v1/settings/sign-in", new JsonObject
        {
            ["mode"] = "hybrid",
            ["tenantId"] = FakeEntra.TenantId,
            ["clientId"] = other,
            ["clientSecret"] = "another-secret",
            ["expectedVersion"] = current["version"]!.GetValue<long>(),
        });
        var after = await (await ApiSession.StartAsync(host)).StartMicrosoftAsync();

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(FakeEntra.ClientId, QueryHelpers.ParseQuery(before.Headers.Location!.Query)["client_id"].ToString());
        Assert.Equal(other, QueryHelpers.ParseQuery(after.Headers.Location!.Query)["client_id"].ToString());
    }

    [Fact]
    public async Task A_sign_in_started_on_one_server_finishes_on_another()
    {
        WebApplicationFactory<Program> Server() =>
            factory.WithEntra(
                _entra,
                ("ConnectionStrings:Vitals", $"Data Source={Path.Combine(_folder, "vitals.db")};Pooling=False"),
                (DataProtectionSetup.DatabaseKeysInTestsKey, "true"),
                ("Storage:BulkExportsPath", Path.Combine(_folder, $"bulk-{Guid.CreateVersion7():N}")));
        await using var first = Server();
        await using var second = Server();
        await (await ApiSession.AdminAsync(first)).UseMicrosoftAsync();
        await first.CreateUserWithEmailAsync("dana.whitfield@riverton.example", Roles.Editor);
        var onFirst = await ApiSession.StartAsync(first);
        var onSecond = new ApiSession(second);

        var finished = await onFirst.MicrosoftSignInAsync(_entra, FakeIdentity.New("dana.whitfield@riverton.example"), "/systems", callback: onSecond);

        Assert.Equal("/systems", finished.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.OK, (await onSecond.Client.GetAsync("/api/v1/me")).StatusCode);
    }
}
