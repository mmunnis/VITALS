using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

/// <summary>
/// The person filter as the screens' addresses say it (<c>person=dwhitfield</c>, the audit history spec, 3.1 and 3.2):
/// by user name, or VITALS; and the records a link field points at, named.
/// </summary>
public class AuditPeopleTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task The_log_and_a_history_filter_by_user_name_and_a_history_by_vitals()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await factory.CreateUserAsync(FactoryExtensions.NewUserName("people"), Roles.Editor);
        var session = await ApiSession.SignInAsync(factory, editor.UserName!, VitalsApiFactory.UserPassword);
        var system = await session.CreateSystemAsync(templates.System);
        var admin = await ApiSession.AdminAsync(factory);

        var byName = (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit/saves?userName={editor.UserName!.ToUpperInvariant()}&area=records"))!;
        var nobody = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/audit/saves?userName=nobody-at-all"))!;
        var history = (await session.Client.GetFromJsonAsync<JsonObject>($"/api/v1/records/{system.Id()}/history?userName={editor.UserName}"))!;
        var vitals = (await session.Client.GetFromJsonAsync<JsonObject>($"/api/v1/records/{system.Id()}/history?who=automatic"))!;

        Assert.Equal(system.Id().ToString(), Assert.Single(byName["saves"]!.AsArray())!["events"]![0]!["entityId"]!.GetValue<string>());
        Assert.Empty(nobody["saves"]!.AsArray());
        Assert.Single(history["saves"]!.AsArray());
        Assert.Empty(vitals["saves"]!.AsArray());
    }

    [Fact]
    public async Task The_record_a_link_field_points_at_is_named()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var upstream = await editor.CreateSystemAsync(templates.System, RecordApi.UniqueName("Riverton ERP"));
        var request = RecordApi.NewSystem(templates.System);
        request["values"] = new JsonObject { ["upstream"] = new JsonObject { ["recordId"] = upstream.Id() } };
        request["extraFields"] = new JsonArray(new JsonObject { ["key"] = "upstream", ["section"] = "vendor", ["label"] = "Upstream system", ["type"] = "recordLink" });
        var system = await (await editor.Client.PostAsJsonAsync("/api/v1/systems", request)).JsonAsync();

        var history = (await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/records/{system.Id()}/history"))!;

        Assert.Contains(upstream["name"]!.GetValue<string>(), history["records"]!.AsArray().Select(r => r!["name"]!.GetValue<string>()));
        var field = Assert.Single(history["saves"]![0]!["events"]![0]!["fields"]!.AsArray(), f => f!["key"]!.GetValue<string>() == "upstream")!;
        Assert.Equal(("Upstream system", "recordLink"), (field["label"]!.GetValue<string>(), field["type"]!.GetValue<string>()));
    }
}
