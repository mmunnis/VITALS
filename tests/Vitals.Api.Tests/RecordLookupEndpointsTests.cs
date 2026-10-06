using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class RecordLookupEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task Readers_find_systems_components_and_host_names()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var tag = Guid.NewGuid().ToString("N")[..8];
        var system = RecordApi.NewSystem(templates.System, $"Lookup {tag}");
        system["values"] = new JsonObject { ["environments"] = new JsonArray(new JsonObject { ["host"] = $"lk{tag}-p01.corp.riverton.example", ["aliases"] = new JsonArray($"lk{tag}-old.corp.riverton.example") }) };
        var created = await (await editor.Client.PostAsJsonAsync("/api/v1/systems", system)).JsonAsync();
        var component = await (await editor.Client.PostAsJsonAsync($"/api/v1/systems/{created.Id()}/components", new { templateId = templates.Component, name = $"Feed {tag}" })).JsonAsync();
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var byName = await (await reader.Client.GetAsync($"/api/v1/records/lookup?q={tag}")).JsonArrayAsync();
        var byHost = await (await reader.Client.GetAsync($"/api/v1/records/lookup?q=LK{tag}")).JsonArrayAsync();

        Assert.Equal(
            [(created.Id(), "system", "name"), (component.Id(), "component", "name")],
            byName.Select(i => (i!["recordId"]!.GetValue<Guid>(), i["kind"]!.GetValue<string>(), i["match"]!.GetValue<string>())));
        Assert.Equal($"Lookup {tag}", byName[1]!["systemName"]!.GetValue<string>());
        Assert.Equal(
            [($"lk{tag}-old.corp.riverton.example", "serverAlias", $"lk{tag}-p01.corp.riverton.example"), ($"lk{tag}-p01.corp.riverton.example", "server", null)],
            byHost.Select(i => (i!["host"]!["name"]!.GetValue<string>(), i["host"]!["source"]!.GetValue<string>(), i["host"]!["serverHost"]?.GetValue<string>())));
        Assert.All(byHost, i => Assert.Equal(("host", "environments", "Servers"), (i!["match"]!.GetValue<string>(), i["host"]!["fieldKey"]!.GetValue<string>(), i["host"]!["fieldLabel"]!.GetValue<string>())));
    }

    [Fact]
    public async Task The_text_and_the_limit_are_checked()
    {
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var tooLong = await (await reader.Client.GetAsync($"/api/v1/records/lookup?q={new string('a', 101)}")).ErrorsAsync();
        var tooMany = await (await reader.Client.GetAsync("/api/v1/records/lookup?q=harbor&limit=51")).ErrorsAsync();

        Assert.Equal(["Use at most 100 characters."], tooLong["q"]);
        Assert.Equal(["Use a limit from 1 to 50."], tooMany["limit"]);
        Assert.Empty(await (await reader.Client.GetAsync("/api/v1/records/lookup?q=h")).JsonArrayAsync());
    }

    [Fact]
    public async Task Signed_out_visitors_get_nothing()
    {
        var anonymous = await ApiSession.StartAsync(factory);

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.Client.GetAsync("/api/v1/records/lookup?q=harbor")).StatusCode);
    }
}
