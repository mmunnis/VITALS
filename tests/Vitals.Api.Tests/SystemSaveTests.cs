using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class SystemSaveTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private const string StaleTitle = "Someone else changed this record. Reload it and make your changes again.";
    private const string ArchivedTitle = "This record is archived. Restore it before changing it.";

    [Fact]
    public async Task Saving_with_the_stamp_returns_the_record_with_a_new_stamp()
    {
        var (editor, system) = await SystemAsync();
        var update = RecordApi.UpdateOf(system);
        update["ownerName"] = "Dana Whitfield";
        update["values"]!["vendorName"] = "Northwind Payroll";

        var response = await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", update);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await response.JsonAsync();
        Assert.Equal("Dana Whitfield", saved["ownerName"]!.GetValue<string>());
        Assert.Equal("Northwind Payroll", saved["values"]!["vendorName"]!.GetValue<string>());
        Assert.Empty(saved["missingRequired"]!.AsArray());
        Assert.NotEqual(system.Stamp(), saved.Stamp());
    }

    [Fact]
    public async Task A_stale_stamp_is_a_409_with_the_current_stamp_and_nothing_is_saved()
    {
        var (editor, system) = await SystemAsync();
        var first = RecordApi.UpdateOf(system);
        first["shortDescription"] = "First";
        var saved = await (await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", first)).JsonAsync();
        var second = RecordApi.UpdateOf(system);
        second["shortDescription"] = "Second";

        var response = await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", second);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.JsonAsync();
        Assert.Equal(StaleTitle, problem["title"]!.GetValue<string>());
        Assert.Equal(saved.Stamp(), problem["currentConcurrencyStamp"]!.GetValue<Guid>());
        var current = await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems/{system.Id()}");
        Assert.Equal("First", current!["shortDescription"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("concurrencyStamp")]
    [InlineData("values")]
    [InlineData("extraFields")]
    [InlineData("ownerEmail")]
    public async Task A_save_that_leaves_out_a_member_is_a_400_not_a_409(string member)
    {
        var (editor, system) = await SystemAsync();
        var update = RecordApi.UpdateOf(system);
        update.Remove(member);

        var response = await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", update);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_save_with_null_values_is_refused_at_values()
    {
        var (editor, system) = await SystemAsync();
        var update = RecordApi.UpdateOf(system);
        update["values"] = null;
        update["extraSections"] = null;

        var errors = await (await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", update)).ErrorsAsync();

        Assert.Equal(["values", "extraSections"], errors.Keys);
    }

    [Fact]
    public async Task A_save_with_null_extra_fields_is_refused_at_extra_fields()
    {
        var (editor, system) = await SystemAsync();
        var update = RecordApi.UpdateOf(system);
        update["extraFields"] = null;

        var errors = await (await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", update)).ErrorsAsync();

        Assert.Equal(["extraFields"], errors.Keys);
        Assert.Equal(["Send the record's own fields ([] when there are none)."], errors["extraFields"]);
    }

    [Fact]
    public async Task Save_errors_come_back_at_the_documented_paths()
    {
        var (editor, system) = await SystemAsync();
        var update = RecordApi.UpdateOf(system);
        update["aliases"] = new JsonArray("HHR", new string('x', 201));
        update["shortDescription"] = new string('d', 501);
        update["ownerName"] = new string('o', 201);
        update["classCode"] = "Z";
        update["values"]!["renewalDate"] = "soon";

        var errors = await (await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", update)).ErrorsAsync();

        Assert.Equal(["Use at most 200 characters."], errors["aliases[1]"]);
        Assert.Equal(["Use at most 500 characters."], errors["shortDescription"]);
        Assert.Equal(["Use at most 200 characters."], errors["ownerName"]);
        Assert.Equal(["Z is not a system class."], errors["classCode"]);
        Assert.True(errors.ContainsKey("values.renewalDate"));
    }

    [Fact]
    public async Task Saving_an_unknown_system_is_404()
    {
        var (editor, system) = await SystemAsync();

        var response = await editor.Client.PutAsJsonAsync($"/api/v1/systems/{Guid.NewGuid()}", RecordApi.UpdateOf(system));

        Assert.Equal("This system does not exist.", await response.ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task A_component_is_not_found_under_systems()
    {
        var (editor, system) = await SystemAsync();
        var templates = await factory.ReferenceDataAsync();
        var component = await (await editor.Client.PostAsJsonAsync($"/api/v1/systems/{system.Id()}/components", new { name = RecordApi.UniqueName("Feed"), templateId = templates.Component })).JsonAsync();

        var read = await editor.Client.GetAsync($"/api/v1/systems/{component.Id()}");
        var asSystem = RecordApi.UpdateOf(component);
        asSystem["classCode"] = "A";
        var saved = await editor.Client.PutAsJsonAsync($"/api/v1/systems/{component.Id()}", asSystem);
        var archived = await editor.Client.DeleteAsync($"/api/v1/systems/{component.Id()}");

        Assert.Equal("This system does not exist.", await read.ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This system does not exist.", await saved.ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This system does not exist.", await archived.ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.False((await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/components/{component.Id()}"))!["isArchived"]!.GetValue<bool>());
    }

    [Fact]
    public async Task A_key_repeated_in_values_is_refused_at_values()
    {
        var (editor, system) = await SystemAsync();
        var update = RecordApi.UpdateOf(system).ToJsonString().Replace("\"values\":{}", "\"values\":{\"vendorName\":\"A\",\"vendorName\":\"B\"}", StringComparison.Ordinal);

        var errors = await (await editor.Client.PutAsync($"/api/v1/systems/{system.Id()}", RecordApi.RawJson(update))).ErrorsAsync();

        Assert.Contains("\"vendorName\":\"B\"", update, StringComparison.Ordinal);
        Assert.Equal(["values"], errors.Keys);
    }

    [Fact]
    public async Task Archiving_returns_the_archived_system_which_the_list_shows_only_when_asked()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var owner = RecordApi.UniqueName("Owner");
        var body = RecordApi.NewSystem(templates.System);
        body["ownerName"] = owner;
        var system = await (await editor.Client.PostAsJsonAsync("/api/v1/systems", body)).JsonAsync();

        var response = await editor.Client.DeleteAsync($"/api/v1/systems/{system.Id()}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var archived = await response.JsonAsync();
        Assert.True(archived["isArchived"]!.GetValue<bool>());
        Assert.NotEqual(system.Stamp(), archived.Stamp());
        Assert.Empty(await ListedIdsAsync(editor, owner, archived: false));
        Assert.Equal([system.Id()], await ListedIdsAsync(editor, owner, archived: true));
        var read = await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems/{system.Id()}");
        Assert.True(read!["isArchived"]!.GetValue<bool>());
    }

    [Fact]
    public async Task An_archived_system_is_read_only_until_it_is_restored()
    {
        var (editor, system) = await SystemAsync();
        var archived = await (await editor.Client.DeleteAsync($"/api/v1/systems/{system.Id()}")).JsonAsync();

        var refused = await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", RecordApi.UpdateOf(archived));
        var restore = await editor.Client.PostAsync($"/api/v1/records/{system.Id()}/restore", content: null);

        var problem = await refused.ProblemAsync(HttpStatusCode.Conflict);
        Assert.Equal(ArchivedTitle, problem["title"]!.GetValue<string>());
        Assert.False(problem.ContainsKey("currentConcurrencyStamp"));
        Assert.Equal(HttpStatusCode.OK, restore.StatusCode);
        var restored = await restore.JsonAsync();
        Assert.False(restored["isArchived"]!.GetValue<bool>());
        Assert.Equal(HttpStatusCode.OK, (await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", RecordApi.UpdateOf(restored))).StatusCode);
    }

    [Fact]
    public async Task Restoring_into_a_taken_name_is_a_conflict()
    {
        var (editor, system) = await SystemAsync();
        var name = system["name"]!.GetValue<string>();
        await editor.Client.DeleteAsync($"/api/v1/systems/{system.Id()}");
        await editor.CreateSystemAsync((await factory.ReferenceDataAsync()).System, name);

        var response = await editor.Client.PostAsync($"/api/v1/records/{system.Id()}/restore", content: null);

        Assert.Equal($"A system named {name} already exists.", await response.ProblemTitleAsync(HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Archiving_or_restoring_an_unknown_record_is_404()
    {
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);

        Assert.Equal("This system does not exist.", await (await editor.Client.DeleteAsync($"/api/v1/systems/{Guid.NewGuid()}")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This system or component does not exist.", await (await editor.Client.PostAsync($"/api/v1/records/{Guid.NewGuid()}/restore", content: null)).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Readers_cannot_save_archive_or_restore()
    {
        var (_, system) = await SystemAsync();
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", RecordApi.UpdateOf(system))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.DeleteAsync($"/api/v1/systems/{system.Id()}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.PostAsync($"/api/v1/records/{system.Id()}/restore", content: null)).StatusCode);
    }

    [Fact]
    public async Task Saving_and_archiving_need_the_antiforgery_token()
    {
        var (editor, system) = await SystemAsync();
        editor.SendXsrfHeader = false;

        Assert.Equal(AntiforgeryMiddleware.Title, await (await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", RecordApi.UpdateOf(system))).ProblemTitleAsync(HttpStatusCode.BadRequest));
        Assert.Equal(AntiforgeryMiddleware.Title, await (await editor.Client.DeleteAsync($"/api/v1/systems/{system.Id()}")).ProblemTitleAsync(HttpStatusCode.BadRequest));
    }

    private async Task<(ApiSession Editor, JsonObject System)> SystemAsync()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        return (editor, await editor.CreateSystemAsync(templates.System));
    }

    private static async Task<List<Guid>> ListedIdsAsync(ApiSession session, string owner, bool archived)
    {
        var page = await session.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems?owner={Uri.EscapeDataString(owner)}&archived={archived}");
        return page!["items"]!.AsArray().Select(i => i!.Id()).ToList();
    }
}
