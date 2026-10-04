using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data;

namespace Vitals.Api.Tests;

public class UpgradeTemplateTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task Upgrading_moves_the_record_to_the_newest_version_and_returns_the_errors_of_carried_values()
    {
        var (editor, system, templateId) = await SystemOnTemplateWithNewVersionAsync();

        var response = await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/upgrade-template", new { concurrencyStamp = system.Stamp() });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var outcome = await response.JsonAsync();
        var record = outcome["record"]!;
        Assert.Equal(2, record["templateVersion"]!.GetValue<int>());
        Assert.Equal(templateId, record["templateId"]!.GetValue<Guid>());
        Assert.Contains(record["layout"]!.AsArray().SelectMany(s => s!["fields"]!.AsArray()), f => f!["key"]!.GetValue<string>() == "buildNotes");
        Assert.Equal("ABC-12345", record["values"]!["code"]!.GetValue<string>());
        Assert.Equal(["values.code"], outcome["errors"]!.AsObject().Select(e => e.Key));
        Assert.NotEqual(system.Stamp(), record.Stamp());
    }

    [Fact]
    public async Task A_record_already_on_the_newest_version_comes_back_unchanged_with_no_errors()
    {
        var (editor, system, _) = await SystemOnTemplateWithNewVersionAsync();
        var upgraded = (await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/upgrade-template", new { concurrencyStamp = system.Stamp() })).JsonAsync())["record"]!;

        var response = await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/upgrade-template", new { concurrencyStamp = upgraded.Stamp() });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var outcome = await response.JsonAsync();
        Assert.Equal(2, outcome["record"]!["templateVersion"]!.GetValue<int>());
        Assert.Equal(upgraded.Stamp(), outcome["record"]!.Stamp());
        Assert.Empty(outcome["errors"]!.AsObject());
    }

    [Fact]
    public async Task A_stale_stamp_is_a_409_with_the_current_stamp()
    {
        var (editor, system, _) = await SystemOnTemplateWithNewVersionAsync();
        var update = RecordApi.UpdateOf(system);
        update["shortDescription"] = "Changed first";
        var saved = await (await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", update)).JsonAsync();

        var response = await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/upgrade-template", new { concurrencyStamp = system.Stamp() });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(saved.Stamp(), (await response.JsonAsync())["currentConcurrencyStamp"]!.GetValue<Guid>());
    }

    [Fact]
    public async Task A_broken_record_only_definition_is_a_400_and_nothing_is_saved()
    {
        var (editor, system, _) = await SystemOnTemplateWithNewVersionAsync();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
            var stored = await db.Records.SingleAsync(r => r.Id == system.Id());
            stored.Document = """{"schemaVersion":1,"values":{"code":"ABC-12345"},"extraFields":[{"key":"Bad Key","section":"overview","label":"Odd","type":"text"}]}""";
            await db.SaveChangesAsync();
        }

        var response = await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/upgrade-template", new { concurrencyStamp = system.Stamp() });

        Assert.True((await response.ErrorsAsync()).ContainsKey("extraFields[0].key"));
        var after = await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems/{system.Id()}");
        Assert.Equal(1, after!["templateVersion"]!.GetValue<int>());
        Assert.Equal(system.Stamp(), after.Stamp());
    }

    [Fact]
    public async Task An_archived_record_cannot_be_upgraded()
    {
        var (editor, system, _) = await SystemOnTemplateWithNewVersionAsync();
        var archived = await (await editor.Client.DeleteAsync($"/api/v1/systems/{system.Id()}")).JsonAsync();

        var response = await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/upgrade-template", new { concurrencyStamp = archived.Stamp() });

        Assert.Equal("This record is archived. Restore it before changing it.", await response.ProblemTitleAsync(HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task An_upgrade_without_a_stamp_is_a_bad_request_and_an_unknown_record_is_404()
    {
        var (editor, system, _) = await SystemOnTemplateWithNewVersionAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/upgrade-template", new { })).StatusCode);
        Assert.Equal("This system or component does not exist.", await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{Guid.NewGuid()}/upgrade-template", new { concurrencyStamp = system.Stamp() })).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Readers_cannot_upgrade_and_editors_need_the_antiforgery_token()
    {
        var (editor, system, _) = await SystemOnTemplateWithNewVersionAsync();
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);
        editor.SendXsrfHeader = false;

        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/upgrade-template", new { concurrencyStamp = system.Stamp() })).StatusCode);
        Assert.Equal(AntiforgeryMiddleware.Title, await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/upgrade-template", new { concurrencyStamp = system.Stamp() })).ProblemTitleAsync(HttpStatusCode.BadRequest));
    }

    /// <summary>
    /// A system on version 1 of a template of its own with code "ABC-12345"; version 2 adds a field and limits code to
    /// 5 characters, so the carried value fails the new rule.
    /// </summary>
    private async Task<(ApiSession Editor, JsonObject System, Guid TemplateId)> SystemOnTemplateWithNewVersionAsync()
    {
        await factory.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(factory);
        var created = await admin.Client.PostAsJsonAsync("/api/v1/templates", new
        {
            name = RecordApi.UniqueName("Upgradable"),
            appliesTo = "system",
            sections = new[] { new { key = "build", title = "Build", order = 40 } },
            fields = new[] { new { key = "code", section = "build", label = "Code", type = "text", order = 10 } },
        });
        var template = await created.JsonAsync();

        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var body = RecordApi.NewSystem(template.Id());
        body["values"] = new JsonObject { ["code"] = "ABC-12345" };
        var system = await (await editor.Client.PostAsJsonAsync("/api/v1/systems", body)).JsonAsync();

        var saved = await admin.Client.PutAsJsonAsync($"/api/v1/templates/{template.Id()}", new
        {
            expectedVersion = 1,
            sections = new[] { new { key = "build", title = "Build", order = 40 } },
            fields = new object[]
            {
                new { key = "code", section = "build", label = "Code", type = "text", settings = new { maxLength = 5 }, order = 10 },
                new { key = "buildNotes", section = "build", label = "Build notes", type = "richText", order = 20 },
            },
        });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        return (editor, system, template.Id());
    }
}
