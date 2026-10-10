using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Tests.Support;
using Vitals.Core;

namespace Vitals.Api.Tests;

/// <summary>What the Lookups page and the Administration overview read (the admin screens spec, 3.1 and 3.3).</summary>
public class AdminOverviewTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public async Task A_lookup_lists_usage_says_how_much_each_value_is_used_and_who_changed_it_last()
    {
        var fresh = factory.With();
        var templates = await fresh.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(fresh);
        var me = await admin.Client.GetFromJsonAsync<MeResponse>("/api/v1/me");
        var harbor = await SystemAsync(admin, templates.System, "Harbor HR", "Vended", "A", """[ { "id": "0192a7c4-0000-7000-8000-000000000001", "host": "hrapp01.riverton.example", "environment": "Production" } ]""");
        var keystone = await SystemAsync(admin, templates.System, "Keystone Access", "Vended", "A");
        await SystemAsync(admin, templates.System, "Grants Tracker", "Developed", "B");
        var retired = await SystemAsync(admin, templates.System, "Retired HR", "Vended", "A");
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.DeleteAsync($"/api/v1/systems/{retired}")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await admin.Client.PostAsJsonAsync($"/api/v1/records/{harbor}/links", new { toRecordId = keystone, linkTypeCode = "depends-on" })).StatusCode);

        var classes = await UsageAsync(admin, "SystemClass");
        var types = await UsageAsync(admin, "systemtype");
        var environments = await UsageAsync(admin, "Environment");
        var links = await UsageAsync(admin, "LinkType");

        Assert.Equal([("A", 3, 3), ("B", 1, 1), ("C", 0, 0), ("D", 0, 0)], classes.Values.Select(v => (v.Code, v.Uses, v.Records)));
        Assert.Equal([("Vended", 3, 3), ("Developed", 1, 1)], types.Values.Select(v => (v.Code, v.Uses, v.Records)));
        Assert.Equal([("Development", 0, 0), ("Production", 1, 1)], environments.Values.Select(v => (v.Code, v.Uses, v.Records)));
        Assert.Equal([("depends-on", 1, 1), ("replaced-by", 0, 0)], links.Values.Select(v => (v.Code, v.Uses, v.Records)));
        Assert.Equal(Today, classes.Today);
        Assert.Equal(
            [("Grants Tracker", "B", Today, Today.AddDays(180)), ("Harbor HR", "A", Today, Today.AddDays(90)), ("Keystone Access", "A", Today, Today.AddDays(90))],
            classes.Reviews.Select(r => (r.Name, r.ClassCode, r.BasedOn, r.NextReviewDue)));
        Assert.Empty(types.Reviews);
        Assert.Null(classes.LastChange!.ById);

        var list = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/lookups/SystemClass"))!;
        list["values"]![1]!["label"] = "B (yearly)";
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.PutAsJsonAsync("/api/v1/lookups/SystemClass", new { values = list["values"], expectedVersion = list["version"]!.GetValue<long>() })).StatusCode);
        Assert.Equal((me!.Id, "Administrator"), ((await UsageAsync(admin, "SystemClass")).LastChange!.ById, (await UsageAsync(admin, "SystemClass")).LastChange!.ByName));
    }

    [Fact]
    public async Task Usage_is_for_administrators_and_known_lists()
    {
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var admin = await ApiSession.AdminAsync(factory);

        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.GetAsync("/api/v1/lookups/SystemClass/usage")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.Client.GetAsync("/api/v1/lookups/Colours/usage")).StatusCode);
    }

    [Fact]
    public async Task The_overview_says_what_each_admin_page_holds_and_who_changed_it_last()
    {
        var fresh = factory.With();
        var templates = await fresh.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(fresh);
        var me = await admin.Client.GetFromJsonAsync<MeResponse>("/api/v1/me");
        Assert.Equal(HttpStatusCode.Created, (await admin.Client.PostAsJsonAsync("/api/v1/users", new { userName = "rtanaka", displayName = "Rob Tanaka", roles = new[] { "Reader", "Editor" } })).StatusCode);
        var guesses = await ApiSession.StartAsync(fresh);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await guesses.LoginAsync("rtanaka", "wrong-password");
        }

        var settings = new { defaultReviewCycleDays = 365, expiryReminderWindows = new[] { 90, 30, 7 }, organizationName = "Riverton County IT", publicAddress = (string?)null, expectedVersion = 0 };
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.PutAsJsonAsync("/api/v1/settings", settings)).StatusCode);
        await SystemAsync(admin, templates.System, "Harbor HR", "Vended", "A");

        var overview = (await admin.Client.GetFromJsonAsync<AdminOverviewResponse>("/api/v1/admin/overview", VitalsJson.Options))!;

        Assert.Equal((2, 2), (overview.Users.Accounts, overview.Users.Active));
        Assert.Equal(["Administrator"], overview.Users.Administrators.Select(a => a.DisplayName));
        Assert.Equal(["Administrator", "Rob Tanaka"], overview.Users.WithoutEmail.Select(a => a.DisplayName));
        Assert.Equal(("Rob Tanaka’s account was created", me!.Id), (overview.Users.LastChange!.What, overview.Users.LastChange.ById));
        Assert.Equal((4, 10, 0), (overview.Lookups.Lists, overview.Lookups.Values, overview.Lookups.NotOffered));
        Assert.Equal((2, 0), (overview.Templates.Templates, overview.Templates.RecordsOnOlderVersion));
        Assert.Equal(("Riverton County IT", 365, (string?)null), (overview.Settings.OrganizationName, overview.Settings.DefaultReviewCycleDays, overview.Settings.PublicAddress));
        Assert.Equal(("Organization name, Default review cycle and Reminder windows", me.Id), (overview.Settings.LastChange!.What, overview.Settings.LastChange.ById));
        Assert.Equal(("#111B27", "letter", (OverviewChangeResponse?)null), (overview.ExportTheme.Accent, overview.ExportTheme.Paper, overview.ExportTheme.LastChange));
        Assert.Equal((false, (OverviewChangeResponse?)null, (DateTimeOffset?)null), (overview.Reminders.Enabled, overview.Reminders.LastChange, overview.Reminders.Status.NextRunAt));
        Assert.Equal(("Interface v1", (Guid?)null), (overview.Templates.LastChange!.What, overview.Templates.LastChange.ById));
        Assert.Equal((1, 5, 1, 365), (overview.Audit.SignInsToday, overview.Audit.FailedLast7Days, overview.Audit.LockoutsLast7Days, overview.Audit.KeptDays));
        Assert.InRange(overview.Audit.ChangesLast7Days, 4, 100);
        Assert.Equal(("Harbor HR", me.Id), (overview.Audit.Newest!.Events[0].What, overview.Audit.Newest.UserId));
    }

    [Fact]
    public async Task The_overview_names_what_changed_in_the_export_theme_and_the_reminder_settings()
    {
        var fresh = factory.With(("PublicAddress", "https://vitals.riverton.example"));
        var admin = await ApiSession.AdminAsync(fresh);
        var theme = new { organizationName = (string?)null, logoId = (Guid?)null, accent = "#17406E", headingFont = "Barlow Condensed", bodyFont = "Public Sans", footerLine = (string?)null, paper = "a4", expectedVersion = 0 };
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.PutAsJsonAsync("/api/v1/settings/export-theme", theme)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.PutAsJsonAsync("/api/v1/settings/export-theme", theme with { accent = "#1D4E89", expectedVersion = 1 })).StatusCode);
        var reminders = new
        {
            enabled = true,
            smtp = new { host = "smtp-relay.riverton.example", port = 587, security = "startTls", userName = (string?)null, password = (string?)null },
            senderName = "VITALS",
            senderAddress = "vitals@riverton.example",
            runAt = "07:00",
            windows = new[] { 90, 30, 7 },
            overdueRepeatDays = 7,
            expectedVersion = 0,
        };
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.PutAsJsonAsync("/api/v1/settings/reminders", reminders)).StatusCode);

        var overview = (await admin.Client.GetFromJsonAsync<AdminOverviewResponse>("/api/v1/admin/overview", VitalsJson.Options))!;

        Assert.Equal(("#1D4E89", "a4", "Accent colour"), (overview.ExportTheme.Accent, overview.ExportTheme.Paper, overview.ExportTheme.LastChange!.What));
        Assert.Equal((true, "Reminders turned on"), (overview.Reminders.Enabled, overview.Reminders.LastChange!.What));
        Assert.NotNull(overview.Reminders.Status.NextRunAt);
    }

    [Fact]
    public async Task Only_administrators_read_the_overview()
    {
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.GetAsync("/api/v1/admin/overview")).StatusCode);
    }

    private static async Task<LookupUsageResponse> UsageAsync(ApiSession admin, string category)
    {
        var response = await admin.Client.GetAsync($"/api/v1/lookups/{category}/usage");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<LookupUsageResponse>(VitalsJson.Options))!;
    }

    private static async Task<Guid> SystemAsync(ApiSession session, Guid template, string name, string type, string systemClass, string? servers = null)
    {
        var body = RecordApi.NewSystem(template, name);
        body["typeCode"] = type;
        body["classCode"] = systemClass;
        body["values"] = new JsonObject { ["vendorName"] = "Northwind" };
        if (servers is not null)
        {
            body["values"]!["environments"] = JsonNode.Parse(servers);
        }

        var response = await session.Client.PostAsJsonAsync("/api/v1/systems", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.JsonAsync()).Id();
    }
}
