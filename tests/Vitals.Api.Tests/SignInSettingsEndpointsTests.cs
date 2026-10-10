using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Settings;

namespace Vitals.Api.Tests;

/// <summary>
/// The Sign-in page's API (the SSO spec, 3.2 and 5): the settings for Administrators, the secret never returned and
/// audited only as changed, the lock-out guard, configuration winning, and the connection test against the fake Microsoft.
/// </summary>
public sealed class SignInSettingsEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private const string Url = "/api/v1/settings/sign-in";

    private readonly FakeEntra _entra = new();

    private WebApplicationFactory<Program> Host(params (string Key, string? Value)[] settings) =>
        factory.With([.. FakeEntra.Configuration, .. settings]).WithWebHostBuilder(builder => builder.ConfigureTestServices(_entra.InstallIn));

    private static JsonObject Hybrid(long version, string? secret = FakeEntra.ClientSecret) => new()
    {
        ["mode"] = "hybrid",
        ["tenantId"] = FakeEntra.TenantId,
        ["tenantName"] = "Riverton County",
        ["clientId"] = FakeEntra.ClientId,
        ["clientSecret"] = secret,
        ["allowedGroups"] = new JsonArray(new JsonObject { ["id"] = "3f2a9c1e-7b44-4d0e-9a51-8c6e2f17b3d0", ["name"] = "IT staff (all)" }),
        ["expectedVersion"] = version,
    };

    private static async Task<JsonObject> GetAsync(ApiSession session) => (await session.Client.GetFromJsonAsync<JsonObject>(Url))!;

    [Fact]
    public async Task Only_administrators_see_or_change_the_sign_in_settings()
    {
        await using var host = Host();
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);

        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.PutAsJsonAsync(Url, Hybrid(0))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.PostAsJsonAsync($"{Url}/test", new { tenantId = FakeEntra.TenantId, clientId = FakeEntra.ClientId })).StatusCode);
    }

    [Fact]
    public async Task A_new_install_is_local_with_the_redirect_uri_built_from_the_public_address()
    {
        await using var host = Host(("PublicAddress", "https://vitals.riverton.example/"));
        var admin = await ApiSession.AdminAsync(host);

        var settings = await GetAsync(admin);

        Assert.Equal(("local", false, false, 0L), (settings["mode"]!.GetValue<string>(), settings["clientSecret"]!["set"]!.GetValue<bool>(), settings["microsoftReady"]!.GetValue<bool>(), settings["version"]!.GetValue<long>()));
        Assert.Equal(("https://vitals.riverton.example/signin-oidc", "login.fake.example"), (settings["redirectUri"]!.GetValue<string>(), settings["authority"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Saved_settings_come_back_without_the_secret_which_the_audit_log_records_only_as_changed()
    {
        await using var host = Host();
        var admin = await ApiSession.AdminAsync(host);

        var response = await admin.Client.PutAsJsonAsync(Url, Hybrid(0));
        var text = await response.Content.ReadAsStringAsync();
        var read = await admin.Client.GetStringAsync(Url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain(FakeEntra.ClientSecret, text, StringComparison.Ordinal);
        Assert.DoesNotContain(FakeEntra.ClientSecret, read, StringComparison.Ordinal);
        var saved = JsonNode.Parse(text)!;
        Assert.Equal(("hybrid", FakeEntra.TenantId, "Riverton County", FakeEntra.ClientId, true, true, 1L), (saved["mode"]!.GetValue<string>(), saved["tenantId"]!.GetValue<string>(), saved["tenantName"]!.GetValue<string>(), saved["clientId"]!.GetValue<string>(), saved["clientSecret"]!["set"]!.GetValue<bool>(), saved["microsoftReady"]!.GetValue<bool>(), saved["version"]!.GetValue<long>()));
        Assert.Equal("Administrator", saved["clientSecret"]!["changedByName"]!.GetValue<string>());
        Assert.Equal("3f2a9c1e-7b44-4d0e-9a51-8c6e2f17b3d0", saved["allowedGroups"]![0]!["id"]!.GetValue<string>());
        await using var scope = host.Services.CreateAsyncScope();
        var events = await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().AuditEvents.AsNoTracking().Where(e => e.EntityType == AuditEntityTypes.Setting).ToListAsync();
        Assert.Equal([SignInSettingsService.SettingsKey, SignInSettingsService.SecretKey], events.Select(e => e.EntityId).Order(StringComparer.Ordinal));
        Assert.All(events, e => Assert.DoesNotContain(FakeEntra.ClientSecret, e.Changes, StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_save_needs_the_version_read()
    {
        await using var host = Host();
        var admin = await ApiSession.AdminAsync(host);
        await admin.Client.PutAsJsonAsync(Url, Hybrid(0));

        var missing = Hybrid(0);
        missing.Remove("expectedVersion");
        var unversioned = await admin.Client.PutAsJsonAsync(Url, missing);
        var stale = await admin.Client.PutAsJsonAsync(Url, Hybrid(0));

        Assert.Equal(["Send the version you read."], (await unversioned.ErrorsAsync())["expectedVersion"]);
        Assert.Equal(1, (await stale.ProblemAsync(HttpStatusCode.Conflict))["currentVersion"]!.GetValue<long>());
    }

    [Fact]
    public async Task Microsoft_sign_in_needs_the_tenant_the_client_id_and_a_secret()
    {
        await using var host = Host();
        var admin = await ApiSession.AdminAsync(host);

        var errors = await (await admin.Client.PutAsJsonAsync(Url, new JsonObject { ["mode"] = "sso", ["expectedVersion"] = 0 })).ErrorsAsync();

        Assert.Equal(["tenantId", "clientId", "clientSecret"], errors.Keys);
        Assert.All(errors.Values, messages => Assert.Equal([SignInSettingsService.RequiredMessage], messages));
    }

    [Fact]
    public async Task Sso_only_is_refused_while_no_administrator_has_signed_in_with_microsoft()
    {
        await using var host = Host();
        var admin = await ApiSession.AdminAsync(host);
        await admin.Client.PutAsJsonAsync(Url, Hybrid(0));

        var sso = Hybrid(1, secret: null);
        sso["mode"] = "sso";
        var errors = await (await admin.Client.PutAsJsonAsync(Url, sso)).ErrorsAsync();

        Assert.Equal([SignInSettingsService.LockOutMessage], errors["mode"]);
        Assert.Equal("hybrid", (await GetAsync(admin))["mode"]!.GetValue<string>());
    }

    [Fact]
    public async Task Configured_settings_are_named_and_win_over_a_save()
    {
        await using var host = Host(("Auth:Mode", "Hybrid"), ("Auth:Entra:TenantId", FakeEntra.TenantId), ("Auth:Entra:ClientId", FakeEntra.ClientId), ("Auth:Entra:ClientSecret", FakeEntra.ClientSecret));
        var admin = await ApiSession.AdminAsync(host);

        var saved = await (await admin.Client.PutAsJsonAsync(Url, new JsonObject { ["mode"] = "local", ["tenantName"] = "Riverton County", ["expectedVersion"] = 0 })).JsonAsync();

        Assert.Equal(["mode", "tenantId", "clientId", "clientSecret"], saved["configured"]!.AsArray().Select(n => n!.GetValue<string>()));
        Assert.Equal(("hybrid", "Riverton County", true, (DateTime?)null), (saved["mode"]!.GetValue<string>(), saved["tenantName"]!.GetValue<string>(), saved["microsoftReady"]!.GetValue<bool>(), saved["clientSecret"]!["changedAt"]?.GetValue<DateTime>()));
    }

    [Fact]
    public async Task The_test_says_microsoft_answered_and_knows_the_app()
    {
        await using var host = Host();
        var admin = await ApiSession.AdminAsync(host);

        var result = await (await admin.Client.PostAsJsonAsync($"{Url}/test", new { tenantId = FakeEntra.TenantId.ToUpperInvariant(), clientId = FakeEntra.ClientId })).JsonAsync();

        Assert.Equal(("connected", Environment.MachineName, "login.fake.example", FakeEntra.TenantId), (result["outcome"]!.GetValue<string>(), result["server"]!.GetValue<string>(), result["authority"]!.GetValue<string>(), result["tenantId"]!.GetValue<string>()));
        Assert.Equal($"{FakeEntra.Instance}{FakeEntra.TenantId}/v2.0/.well-known/openid-configuration", result["address"]!.GetValue<string>());
        Assert.Null(result["said"]);
    }

    [Fact]
    public async Task The_test_says_when_microsoft_doesnt_know_the_client_id()
    {
        await using var host = Host();
        var admin = await ApiSession.AdminAsync(host);

        var result = await (await admin.Client.PostAsJsonAsync($"{Url}/test", new { tenantId = FakeEntra.TenantId, clientId = "5b7e2c91-0d4a-4f6b-8e13-c2a9f7d6041c" })).JsonAsync();

        Assert.Equal("clientNotFound", result["outcome"]!.GetValue<string>());
        Assert.StartsWith("AADSTS700016: Application with identifier '5b7e2c91-0d4a-4f6b-8e13-c2a9f7d6041c' was not found", result["said"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.DoesNotContain("Trace ID", result["said"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_test_says_when_the_tenant_is_unknown_or_microsoft_isnt_answering()
    {
        await using var host = Host();
        var admin = await ApiSession.AdminAsync(host);

        var unknown = await (await admin.Client.PostAsJsonAsync($"{Url}/test", new { tenantId = "0d5b7f13-c4e8-4a92-8f61-3b2e9a7c05d4", clientId = FakeEntra.ClientId })).JsonAsync();
        _entra.Unreachable = true;
        var down = await (await admin.Client.PostAsJsonAsync($"{Url}/test", new { tenantId = FakeEntra.TenantId, clientId = FakeEntra.ClientId })).JsonAsync();

        Assert.Equal(("tenantNotFound", "AADSTS90002: Tenant '0d5b7f13-c4e8-4a92-8f61-3b2e9a7c05d4' not found. Check to make sure you have the correct tenant ID."), (unknown["outcome"]!.GetValue<string>(), unknown["said"]!.GetValue<string>()));
        Assert.Equal(("unreachable", $"GET {FakeEntra.Instance}{FakeEntra.TenantId}/v2.0/.well-known/openid-configuration · No such host is known. (login.fake.example:443)"), (down["outcome"]!.GetValue<string>(), down["said"]!.GetValue<string>()));
    }

    [Fact]
    public async Task The_test_needs_both_ids()
    {
        await using var host = Host();
        var admin = await ApiSession.AdminAsync(host);

        var errors = await (await admin.Client.PostAsJsonAsync($"{Url}/test", new { tenantId = "", clientId = "riverton" })).ErrorsAsync();

        Assert.Equal(["Fill in the tenant ID first: the test asks Microsoft about it."], errors["tenantId"]);
        Assert.Equal(["Use the ID as Entra shows it: 36 letters, numbers and dashes, like 5b7e2c91-0d4a-…"], errors["clientId"]);
    }
}
