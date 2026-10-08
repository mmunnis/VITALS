using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests;

/// <summary><c>GET dashboard</c> (sub-project 5 spec 3 "5a"). Each test has a database of its own, so the counts are its own.</summary>
public class DashboardEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task A_reader_gets_the_four_panels_with_their_counts()
    {
        var host = factory.With();
        var templates = await host.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);
        var reader = await ApiSession.WithRoleAsync(host, Roles.Reader);
        var harbor = await CreateAsync(editor, templates.System, "Harbor HR", Day(12), owner: "dana.whitfield@riverton.example");
        await CreateAsync(editor, templates.System, "Permit Portal", Day(-3));

        var dashboard = await DashboardAsync(reader, "");
        var editors = await DashboardAsync(editor, "?recentPageSize=1");

        Assert.Equal(DateOnly.FromDateTime(DateTime.UtcNow), DateOnly.Parse(dashboard["today"]!.GetValue<string>(), CultureInfo.InvariantCulture));
        Assert.Equal((false, 2), (dashboard["mine"]!.GetValue<bool>(), dashboard["systems"]!.GetValue<int>()));
        var expiring = dashboard["expiring"]!;
        Assert.Equal((2, 1, 5), (expiring["total"]!.GetValue<int>(), expiring["page"]!.GetValue<int>(), expiring["pageSize"]!.GetValue<int>()));
        var first = expiring["items"]![0]!;
        Assert.Equal(
            ("Permit Portal", "system", "date", "Renewal date", -3, "critical"),
            (first["record"]!["name"]!.GetValue<string>(), first["record"]!["kind"]!.GetValue<string>(), first["kind"]!.GetValue<string>(), first["name"]!.GetValue<string>(), first["daysLeft"]!.GetValue<int>(), first["severity"]!.GetValue<string>()));
        Assert.Equal(("warning", "dana.whitfield@riverton.example"), (expiring["items"]![1]!["severity"]!.GetValue<string>(), expiring["items"]![1]!["owner"]!.GetValue<string>()));
        Assert.Equal(harbor, expiring["items"]![1]!["record"]!["id"]!.GetValue<Guid>());
        Assert.Equal(0, dashboard["review"]!["total"]!.GetValue<int>());

        // Harbor HR has its vendor's name and an owner email: no knowledge entries is all it lacks.
        var incomplete = dashboard["incomplete"]!["items"]!.AsArray();
        Assert.Equal(
            ["Permit Portal: required vendorName Vendor name, ownerEmail, knowledge", "Harbor HR: knowledge"],
            incomplete.Select(i => $"{i!["record"]!["name"]}: {string.Join(", ", i["gaps"]!.AsArray().Select(g => $"{g!["kind"]} {g["fieldKey"]} {g["label"]}".Trim()))}"));
        Assert.Equal(0, dashboard["recent"]!["total"]!.GetValue<int>());
        Assert.Equal((2, "Created"), (editors["recent"]!["total"]!.GetValue<int>(), editors["recent"]!["items"]![0]!["change"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Only_mine_uses_the_accounts_email()
    {
        var host = factory.With();
        var templates = await host.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(host);
        var dana = await host.CreateUserAsync(FactoryExtensions.NewUserName("dana"), Roles.Reader);
        var session = await ApiSession.SignInAsync(host, dana.UserName!, VitalsApiFactory.UserPassword);
        await CreateAsync(admin, templates.System, "Harbor HR", Day(12), owner: "dana.whitfield@riverton.example");
        await CreateAsync(admin, templates.System, "Permit Portal", Day(20));

        var withoutEmail = await DashboardAsync(session, "?mine=true");
        var set = await admin.Client.PutAsJsonAsync($"/api/v1/users/{dana.Id}", new { displayName = "Dana Whitfield", email = "Dana.Whitfield@Riverton.example", roles = new[] { "Reader" }, isActive = true });
        var mine = await DashboardAsync(session, "?mine=true");

        Assert.Equal((false, null, 2), (withoutEmail["mine"]!.GetValue<bool>(), withoutEmail["email"]?.GetValue<string>(), withoutEmail["expiring"]!["total"]!.GetValue<int>()));
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        Assert.Equal((true, "dana.whitfield@riverton.example", 1), (mine["mine"]!.GetValue<bool>(), mine["email"]!.GetValue<string>(), mine["systems"]!.GetValue<int>()));
        Assert.Equal(["Harbor HR"], mine["expiring"]!["items"]!.AsArray().Select(i => i!["record"]!["name"]!.GetValue<string>()));
    }

    [Fact]
    public async Task The_threshold_and_paging_are_parameters()
    {
        var host = factory.With();
        var templates = await host.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);
        for (var i = 0; i < 3; i++)
        {
            await CreateAsync(editor, templates.System, $"System {i}", Day(i));
        }

        var page = await DashboardAsync(editor, "?expiringPage=2&expiringPageSize=2&reviewThresholdDays=0");

        Assert.Equal((3, 2, 2, 1), (page["expiring"]!["total"]!.GetValue<int>(), page["expiring"]!["page"]!.GetValue<int>(), page["expiring"]!["pageSize"]!.GetValue<int>(), page["expiring"]!["items"]!.AsArray().Count));
        Assert.Equal("System 2", page["expiring"]!["items"]![0]!["record"]!["name"]!.GetValue<string>());
    }

    [Fact]
    public async Task Pages_and_the_threshold_outside_their_limits_are_refused()
    {
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var response = await reader.Client.GetAsync("/api/v1/dashboard?expiringPage=0&reviewPageSize=101&incompletePageSize=0&recentPage=0&reviewThresholdDays=-1");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            ["expiringPage", "incompletePageSize", "recentPage", "reviewPageSize", "reviewThresholdDays"],
            (await response.ErrorsAsync()).Keys.Order(StringComparer.Ordinal));
    }

    private static string Day(int days) => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(days).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>A system on the test template with its vendor's name (unless left out) and a renewal date.</summary>
    private static async Task<Guid> CreateAsync(ApiSession session, Guid template, string name, string renewal, string? owner = null)
    {
        var body = RecordApi.NewSystem(template, name);
        body["ownerEmail"] = owner;
        body["values"] = owner is null ? new JsonObject { ["renewalDate"] = renewal } : new JsonObject { ["renewalDate"] = renewal, ["vendorName"] = "Northwind" };
        var response = await session.Client.PostAsJsonAsync("/api/v1/systems", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.JsonAsync()).Id();
    }

    private static async Task<JsonObject> DashboardAsync(ApiSession session, string query)
    {
        var response = await session.Client.GetAsync($"/api/v1/dashboard{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.JsonAsync();
    }
}
