using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests;

public class SettingsEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task Readers_get_the_defaults_with_version_0()
    {
        var reader = await ApiSession.WithRoleAsync(factory.With(), Roles.Reader);

        var settings = await reader.Client.GetStringAsync("/api/v1/settings");

        Assert.Equal("""{"defaultReviewCycleDays":365,"expiryReminderWindows":[90,30,7],"version":0}""", settings);
    }

    [Fact]
    public async Task Saving_needs_the_version_that_was_read()
    {
        var admin = await ApiSession.AdminAsync(factory.With());
        var read = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/settings"))!;
        var request = new { defaultReviewCycleDays = 400, expiryReminderWindows = new[] { 60, 14 }, expectedVersion = read["version"]!.GetValue<long>() };

        var saved = await admin.Client.PutAsJsonAsync("/api/v1/settings", request);
        var stale = await admin.Client.PutAsJsonAsync("/api/v1/settings", request);

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(
            $$"""{"defaultReviewCycleDays":400,"expiryReminderWindows":[60,14],"version":{{read["version"]!.GetValue<long>() + 1}}}""",
            await saved.Content.ReadAsStringAsync());
        var problem = await stale.ProblemAsync(HttpStatusCode.Conflict);
        Assert.Equal("Someone else changed the settings. Reload them and try again.", problem["title"]!.GetValue<string>());
        Assert.Equal(read["version"]!.GetValue<long>() + 1, problem["currentVersion"]!.GetValue<long>());
    }

    [Fact]
    public async Task Validation_errors_come_back_at_the_documented_paths()
    {
        var admin = await ApiSession.AdminAsync(factory);

        var errors = await (await admin.Client.PutAsJsonAsync("/api/v1/settings", new { defaultReviewCycleDays = 0, expiryReminderWindows = new[] { 30, 30, 400 }, expectedVersion = 0 })).ErrorsAsync();

        Assert.Equal(["Use a number of days from 1 to 3650."], errors["defaultReviewCycleDays"]);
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
        var request = new { defaultReviewCycleDays = 365, expiryReminderWindows = new[] { 90, 30, 7 }, expectedVersion = 0 };

        Assert.Equal(HttpStatusCode.OK, (await editor.Client.GetAsync("/api/v1/settings")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.PutAsJsonAsync("/api/v1/settings", request)).StatusCode);
        Assert.Equal(AntiforgeryMiddleware.Title, await (await admin.Client.PutAsJsonAsync("/api/v1/settings", request)).ProblemTitleAsync(HttpStatusCode.BadRequest));
    }
}
