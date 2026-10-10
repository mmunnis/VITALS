using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data;
using Vitals.Data.Entities;
using Vitals.Data.Reminders;
using Vitals.Data.Settings;

namespace Vitals.Api.Tests;

public class SettingsEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task Readers_get_the_defaults_with_version_0()
    {
        var reader = await ApiSession.WithRoleAsync(factory.With(), Roles.Reader);

        var settings = await reader.Client.GetStringAsync("/api/v1/settings");

        Assert.Equal("""{"defaultReviewCycleDays":365,"expiryReminderWindows":[90,30,7],"organizationName":null,"publicAddress":null,"publicAddressConfigured":false,"signInRetentionDays":365,"version":0}""", settings);
    }

    [Fact]
    public async Task Saving_needs_the_version_that_was_read()
    {
        var admin = await ApiSession.AdminAsync(factory.With());
        var read = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/settings"))!;
        var request = new { defaultReviewCycleDays = 400, expiryReminderWindows = new[] { 60, 14 }, organizationName = "Riverton County IT", publicAddress = "https://vitals.riverton.example/", expectedVersion = read["version"]!.GetValue<long>() };

        var saved = await admin.Client.PutAsJsonAsync("/api/v1/settings", request);
        var stale = await admin.Client.PutAsJsonAsync("/api/v1/settings", request);

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(
            $$"""{"defaultReviewCycleDays":400,"expiryReminderWindows":[60,14],"organizationName":"Riverton County IT","publicAddress":"https://vitals.riverton.example","publicAddressConfigured":false,"signInRetentionDays":365,"version":{{read["version"]!.GetValue<long>() + 1}}}""",
            await saved.Content.ReadAsStringAsync());
        var problem = await stale.ProblemAsync(HttpStatusCode.Conflict);
        Assert.Equal("Someone else changed the settings. Reload them and try again.", problem["title"]!.GetValue<string>());
        Assert.Equal(read["version"]!.GetValue<long>() + 1, problem["currentVersion"]!.GetValue<long>());
    }

    [Fact]
    public async Task Keep_sign_in_activity_for_is_saved_audited_and_kept_when_a_save_leaves_it_out()
    {
        var host = factory.With();
        var admin = await ApiSession.AdminAsync(host);
        var request = new { defaultReviewCycleDays = 365, expiryReminderWindows = new[] { 90, 30, 7 }, organizationName = (string?)null, publicAddress = (string?)null, signInRetentionDays = 90, expectedVersion = 0 };

        var saved = await (await admin.Client.PutAsJsonAsync("/api/v1/settings", request)).JsonAsync();
        var again = await (await admin.Client.PutAsJsonAsync("/api/v1/settings", new { defaultReviewCycleDays = 180, expiryReminderWindows = new[] { 90, 30, 7 }, organizationName = (string?)null, publicAddress = (string?)null, expectedVersion = 1 })).JsonAsync();
        var errors = await (await admin.Client.PutAsJsonAsync("/api/v1/settings", request with { signInRetentionDays = 20, expectedVersion = 2 })).ErrorsAsync();

        Assert.Equal((90, 90), (saved["signInRetentionDays"]!.GetValue<int>(), again["signInRetentionDays"]!.GetValue<int>()));
        Assert.Equal(["Use a whole number of days from 30 to 3,650."], errors["signInRetentionDays"]);
        var changed = Assert.Single((await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/audit?entityType=Setting&entityId=SignInRetentionDays"))!["items"]!.AsArray())!;
        Assert.Equal(("create", "90"), (changed["action"]!.GetValue<string>(), changed["changes"]!["value"]!["new"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Validation_errors_come_back_at_the_documented_paths()
    {
        var admin = await ApiSession.AdminAsync(factory);

        var errors = await (await admin.Client.PutAsJsonAsync("/api/v1/settings", new { defaultReviewCycleDays = 0, expiryReminderWindows = new[] { 30, 30, 400 }, organizationName = "Riverton\nIT", publicAddress = "https://vitals.riverton.example/vitals", expectedVersion = 0 })).ErrorsAsync();

        Assert.Equal(["Use a number of days from 1 to 3650."], errors["defaultReviewCycleDays"]);
        Assert.Equal(["Use one line of at most 80 characters."], errors["organizationName"]);
        Assert.Equal([SettingsService.AddressWithPathMessage], errors["publicAddress"]);
        Assert.Equal(["This window is already in the list."], errors["expiryReminderWindows[1]"]);
        Assert.Equal(["Use a number of days from 1 to 365."], errors["expiryReminderWindows[2]"]);
    }

    [Fact]
    public async Task Internal_keys_are_never_returned_or_written()
    {
        var own = factory.With();
        using (var scope = own.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
            db.AppSettings.Add(new AppSettingEntity { Key = "Seed:ReferenceDataVersion", Value = "3" });
            await db.SaveChangesAsync();
        }

        var admin = await ApiSession.AdminAsync(own);
        var read = await admin.Client.GetStringAsync("/api/v1/settings");
        var saved = await admin.Client.PutAsJsonAsync("/api/v1/settings", new JsonObject
        {
            ["defaultReviewCycleDays"] = 365,
            ["expiryReminderWindows"] = new JsonArray(90, 30, 7),
            ["organizationName"] = null,
            ["publicAddress"] = null,
            ["expectedVersion"] = 0,
            ["Seed:ReferenceDataVersion"] = "99",
            ["seed:referenceDataVersion"] = "99",
        });

        Assert.DoesNotContain("seed", read, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.DoesNotContain("seed", await saved.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        using var check = own.Services.CreateScope();
        var stored = await check.ServiceProvider.GetRequiredService<VitalsDbContext>().AppSettings.AsNoTracking().Where(s => s.Key.StartsWith("Seed:")).ToListAsync();
        Assert.Equal("3", Assert.Single(stored).Value);
    }

    [Fact]
    public async Task A_save_without_the_version_is_a_bad_request()
    {
        var admin = await ApiSession.AdminAsync(factory);

        var response = await admin.Client.PutAsJsonAsync("/api/v1/settings", new { defaultReviewCycleDays = 365, expiryReminderWindows = new[] { 90, 30, 7 } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Editors_cannot_change_settings_and_administrators_need_the_antiforgery_token()
    {
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var admin = await ApiSession.AdminAsync(factory);
        admin.SendXsrfHeader = false;
        var request = new { defaultReviewCycleDays = 365, expiryReminderWindows = new[] { 90, 30, 7 }, organizationName = (string?)null, publicAddress = (string?)null, expectedVersion = 0 };

        Assert.Equal(HttpStatusCode.OK, (await editor.Client.GetAsync("/api/v1/settings")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.PutAsJsonAsync("/api/v1/settings", request)).StatusCode);
        Assert.Equal(AntiforgeryMiddleware.Title, await (await admin.Client.PutAsJsonAsync("/api/v1/settings", request)).ProblemTitleAsync(HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task Anyone_can_read_the_organizations_name_even_before_signing_in()
    {
        var own = factory.With();
        var anonymous = new ApiSession(own);
        var before = await anonymous.Client.GetStringAsync("/api/v1/organization");
        var admin = await ApiSession.AdminAsync(own);
        var request = new { defaultReviewCycleDays = 365, expiryReminderWindows = new[] { 90, 30, 7 }, organizationName = " Riverton County IT ", publicAddress = (string?)null, expectedVersion = 0 };
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.PutAsJsonAsync("/api/v1/settings", request)).StatusCode);

        var response = await anonymous.Client.GetAsync("/api/v1/organization");

        Assert.Equal("""{"name":null}""", before);
        Assert.Equal("""{"name":"Riverton County IT"}""", await response.Content.ReadAsStringAsync());
        Assert.True(response.Headers.CacheControl?.NoCache);
    }

    [Fact]
    public async Task A_configured_public_address_is_said_and_kept()
    {
        var admin = await ApiSession.AdminAsync(factory.With(("PublicAddress", "https://vitals.config.riverton.example")));

        var settings = await admin.Client.GetStringAsync("/api/v1/settings");

        Assert.Contains("\"publicAddress\":\"https://vitals.config.riverton.example\",\"publicAddressConfigured\":true", settings, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Startup_moves_a_public_address_saved_with_the_reminder_settings()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-move-{Guid.CreateVersion7():N}");
        Directory.CreateDirectory(folder);
        try
        {
            var database = ("ConnectionStrings:Vitals", (string?)$"Data Source={Path.Combine(folder, "vitals.db")};Pooling=False");
            await using (var before = factory.With(database))
            {
                using var scope = before.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
                db.AppSettings.Add(new AppSettingEntity { Key = ReminderSettingsService.SettingsKey, Value = """{"enabled":false,"publicBaseUrl":"https://vitals.riverton.example"}""" });
                await db.SaveChangesAsync();
            }

            await using var after = factory.With(database);
            var settings = await (await ApiSession.AdminAsync(after)).Client.GetFromJsonAsync<JsonObject>("/api/v1/settings");

            Assert.Equal("https://vitals.riverton.example", settings!["publicAddress"]!.GetValue<string>());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
