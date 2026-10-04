using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class AuditEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task A_reader_reads_a_records_history_newest_first()
    {
        var (editor, system) = await SystemAsync();
        var update = RecordApi.UpdateOf(system);
        update["values"] = new JsonObject { ["vendorName"] = "Northwind" };
        Assert.Equal(HttpStatusCode.OK, (await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", update)).StatusCode);
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var history = (await reader.Client.GetFromJsonAsync<JsonObject>($"/api/v1/records/{system.Id()}/audit"))!;

        Assert.Equal(2, history["total"]!.GetValue<int>());
        var items = history["items"]!.AsArray();
        Assert.Equal(["update", "create"], items.Select(i => i!["action"]!.GetValue<string>()));
        Assert.All(items, i => Assert.Equal(("System", system.Id()), (i!["entityType"]!.GetValue<string>(), i["recordId"]!.GetValue<Guid>())));
        Assert.EndsWith("(test)", items[0]!["userName"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal("Northwind", items[0]!["changes"]!["document"]!["values"]!["vendorName"]!["new"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_reveal_shows_in_the_history_without_the_value()
    {
        var (editor, system) = await SystemAsync(withSecret: true);
        var secretId = system["values"]!["apiKey"]!["id"]!.GetValue<Guid>();
        var url = $"/api/v1/records/{system.Id()}/secrets/apiKey/{secretId}";
        await editor.Client.PutAsJsonAsync(url, new { value = "Marker-Value-91c2" });
        await editor.Client.PostAsync($"{url}/reveal", content: null);

        var history = await editor.Client.GetStringAsync($"/api/v1/records/{system.Id()}/audit");

        var items = JsonNode.Parse(history)!["items"]!.AsArray();
        var reveal = Assert.Single(items, i => i!["action"]!.GetValue<string>() == "reveal")!;
        Assert.Equal(("SecretValue", "apiKey", "Northwind API key"), (reveal["entityType"]!.GetValue<string>(), reveal["changes"]!["fieldKey"]!.GetValue<string>(), reveal["changes"]!["name"]!.GetValue<string>()));
        Assert.Single(items, i => i!["action"]!.GetValue<string>() == "create" && i["entityType"]!.GetValue<string>() == "SecretValue");
        Assert.DoesNotContain("Marker-Value-91c2", history, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Only_administrators_read_the_whole_log_and_it_is_filtered()
    {
        var (editor, system) = await SystemAsync();
        var admin = await ApiSession.AdminAsync(factory);

        var forbidden = await editor.Client.GetAsync("/api/v1/audit");
        var found = (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?entityType=system&action=CREATE&recordId={system.Id()}&from=2000-01-01T00:00:00Z"))!;

        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        var created = Assert.Single(found["items"]!.AsArray())!;
        Assert.Equal(("create", system.Id().ToString()), (created["action"]!.GetValue<string>(), created["entityId"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Bad_filters_and_unknown_records_are_refused()
    {
        var admin = await ApiSession.AdminAsync(factory);

        var errors = await (await admin.Client.GetAsync("/api/v1/audit?pageSize=500&entityType=Widget&action=peek&from=2026-10-04T00:00:00Z&to=2026-10-03T00:00:00Z")).ErrorsAsync();

        Assert.Equal(["action", "entityType", "pageSize", "to"], errors.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("This system or component does not exist.", await (await admin.Client.GetAsync($"/api/v1/records/{Guid.NewGuid()}/audit")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal(HttpStatusCode.Unauthorized, (await new ApiSession(factory).Client.GetAsync($"/api/v1/records/{Guid.NewGuid()}/audit")).StatusCode);
    }

    [Fact]
    public async Task The_history_of_an_archived_record_is_still_readable()
    {
        var (editor, system) = await SystemAsync();
        Assert.Equal(HttpStatusCode.OK, (await editor.Client.DeleteAsync($"/api/v1/systems/{system.Id()}")).StatusCode);
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var history = (await reader.Client.GetFromJsonAsync<JsonObject>($"/api/v1/records/{system.Id()}/audit"))!;

        Assert.Equal(["archive", "create"], history["items"]!.AsArray().Select(i => i!["action"]!.GetValue<string>()));
    }

    [Theory]
    [InlineData("pageSize=0", "pageSize")]
    [InlineData("pageSize=201", "pageSize")]
    [InlineData("page=0", "page")]
    public async Task A_records_history_refuses_paging_out_of_range(string query, string field)
    {
        var (editor, system) = await SystemAsync();

        var errors = await (await editor.Client.GetAsync($"/api/v1/records/{system.Id()}/audit?{query}")).ErrorsAsync();

        Assert.Equal([field], errors.Keys);
    }

    private async Task<(ApiSession Editor, JsonObject System)> SystemAsync(bool withSecret = false)
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var request = RecordApi.NewSystem(templates.System);
        if (withSecret)
        {
            request["values"] = new JsonObject { ["apiKey"] = new JsonObject { ["name"] = "Northwind API key" } };
            request["extraFields"] = new JsonArray(new JsonObject { ["key"] = "apiKey", ["section"] = "vendor", ["label"] = "API key", ["type"] = "secret" });
        }

        var created = await editor.Client.PostAsJsonAsync("/api/v1/systems", request);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        return (editor, await created.JsonAsync());
    }
}
