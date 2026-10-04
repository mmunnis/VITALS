using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class ComponentEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private const string DepthMessage = "Components can nest two levels deep.";

    [Fact]
    public async Task A_component_is_created_under_its_system_and_shows_in_the_tree()
    {
        var (editor, system, templates) = await SystemAsync();

        var response = await editor.Client.PostAsJsonAsync($"/api/v1/systems/{system.Id()}/components", NewComponent(templates, "Payroll export feed"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var component = await response.JsonAsync();
        Assert.Equal($"/api/v1/components/{component.Id()}", response.Headers.Location?.OriginalString);
        Assert.Equal("component", component["kind"]!.GetValue<string>());
        Assert.Equal(system.Id(), component["systemId"]!.GetValue<Guid>());
        Assert.Equal(system["name"]!.GetValue<string>(), component["systemName"]!.GetValue<string>());
        Assert.Null(component["parentComponentId"]);
        var tree = await editor.Client.GetFromJsonAsync<JsonArray>($"/api/v1/systems/{system.Id()}/components");
        Assert.Equal([component.Id()], tree!.Select(n => n!.Id()));
        var read = await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems/{system.Id()}");
        Assert.Equal([component.Id()], read!["components"]!.AsArray().Select(n => n!.Id()));
    }

    [Fact]
    public async Task A_placement_puts_a_component_under_another_one()
    {
        var (editor, system, templates) = await SystemAsync();
        var parent = await CreateAsync(editor, system, templates, "SAML sign-in connector");

        var child = await CreateAsync(editor, system, templates, "Token signing", new JsonObject { ["parentComponentId"] = parent.Id(), ["sortOrder"] = 5 });

        Assert.Equal(parent.Id(), child["parentComponentId"]!.GetValue<Guid>());
        Assert.Equal(5, child["sortOrder"]!.GetValue<int>());
        var tree = await editor.Client.GetFromJsonAsync<JsonArray>($"/api/v1/systems/{system.Id()}/components");
        Assert.Equal([child.Id()], tree!.Single()!["children"]!.AsArray().Select(n => n!.Id()));
        var parentRead = await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/components/{parent.Id()}");
        Assert.Equal([child.Id()], parentRead!["components"]!.AsArray().Select(n => n!.Id()));
    }

    [Fact]
    public async Task A_negative_sort_order_is_refused_on_create_save_and_move()
    {
        var (editor, system, templates) = await SystemAsync();
        var component = await CreateAsync(editor, system, templates, "Nightly roster sync");
        var create = NewComponent(templates, "Roster upload");
        create["placement"] = new JsonObject { ["parentComponentId"] = null, ["sortOrder"] = -1 };
        var save = RecordApi.UpdateOf(component);
        save["placement"] = new JsonObject { ["parentComponentId"] = null, ["sortOrder"] = -2 };

        var created = await (await editor.Client.PostAsJsonAsync($"/api/v1/systems/{system.Id()}/components", create)).ErrorsAsync();
        var saved = await (await editor.Client.PutAsJsonAsync($"/api/v1/components/{component.Id()}", save)).ErrorsAsync();
        var moved = await (await editor.Client.PostAsJsonAsync($"/api/v1/components/{component.Id()}/move", new { parentComponentId = (Guid?)null, sortOrder = -3, concurrencyStamp = component.Stamp() })).ErrorsAsync();

        Assert.Equal(["Use 0 or more."], created["placement.sortOrder"]);
        Assert.Equal(["Use 0 or more."], saved["placement.sortOrder"]);
        Assert.Equal(["Use 0 or more."], moved["sortOrder"]);
    }

    [Fact]
    public async Task Create_and_save_errors_come_back_at_the_documented_paths()
    {
        var (editor, system, templates) = await SystemAsync();
        var top = await CreateAsync(editor, system, templates, "Nightly roster sync");
        var sub = await CreateAsync(editor, system, templates, "Roster upload", new JsonObject { ["parentComponentId"] = top.Id(), ["sortOrder"] = 0 });
        var tooDeep = NewComponent(templates, "Too deep");
        tooDeep["placement"] = new JsonObject { ["parentComponentId"] = sub.Id(), ["sortOrder"] = 0 };
        tooDeep["values"] = new JsonObject { ["unknownField"] = "x" };
        var saveUnderSystem = RecordApi.UpdateOf(top);
        saveUnderSystem["placement"] = new JsonObject { ["parentComponentId"] = system.Id(), ["sortOrder"] = 0 };

        var createErrors = await (await editor.Client.PostAsJsonAsync($"/api/v1/systems/{system.Id()}/components", tooDeep)).ErrorsAsync();
        var saveErrors = await (await editor.Client.PutAsJsonAsync($"/api/v1/components/{top.Id()}", saveUnderSystem)).ErrorsAsync();
        var templateErrors = await (await editor.Client.PostAsJsonAsync($"/api/v1/systems/{system.Id()}/components", new { name = "Wrong template", templateId = templates.System })).ErrorsAsync();

        Assert.Equal([DepthMessage], createErrors["placement.parentComponentId"]);
        Assert.True(createErrors.ContainsKey("values.unknownField"));
        Assert.Equal(["Choose a component of the same system."], saveErrors["placement.parentComponentId"]);
        Assert.Equal(["This template is for systems. Choose a component template."], templateErrors["templateId"]);
    }

    [Fact]
    public async Task A_save_without_a_placement_keeps_the_component_where_it_is()
    {
        var (editor, system, templates) = await SystemAsync();
        var parent = await CreateAsync(editor, system, templates, "Parent");
        var child = await CreateAsync(editor, system, templates, "Child", new JsonObject { ["parentComponentId"] = parent.Id(), ["sortOrder"] = 3 });
        var update = RecordApi.UpdateOf(child);
        update["shortDescription"] = "Renamed nothing, moved nothing";

        var saved = await (await editor.Client.PutAsJsonAsync($"/api/v1/components/{child.Id()}", update)).JsonAsync();

        Assert.Equal(parent.Id(), saved["parentComponentId"]!.GetValue<Guid>());
        Assert.Equal(3, saved["sortOrder"]!.GetValue<int>());
        Assert.NotEqual(child.Stamp(), saved.Stamp());
    }

    [Fact]
    public async Task A_stale_save_is_a_409_with_the_current_stamp_and_a_null_document_part_is_a_400()
    {
        var (editor, system, templates) = await SystemAsync();
        var component = await CreateAsync(editor, system, templates, "Stale");
        var first = RecordApi.UpdateOf(component);
        first["values"] = new JsonObject { ["schedule"] = "Nightly at 02:00" };
        var saved = await (await editor.Client.PutAsJsonAsync($"/api/v1/components/{component.Id()}", first)).JsonAsync();
        var nullValues = RecordApi.UpdateOf(saved);
        nullValues["values"] = null;

        var stale = await editor.Client.PutAsJsonAsync($"/api/v1/components/{component.Id()}", RecordApi.UpdateOf(component));
        var refused = await editor.Client.PutAsJsonAsync($"/api/v1/components/{component.Id()}", nullValues);

        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        var problem = await stale.JsonAsync();
        Assert.Equal("Someone else changed this record. Reload it and make your changes again.", problem["title"]!.GetValue<string>());
        Assert.Equal(saved.Stamp(), problem["currentConcurrencyStamp"]!.GetValue<Guid>());
        Assert.Equal(["values"], (await refused.ErrorsAsync()).Keys);
    }

    [Fact]
    public async Task Moving_needs_the_current_stamp_and_reports_its_error_at_parent_component_id()
    {
        var (editor, system, templates) = await SystemAsync();
        var first = await CreateAsync(editor, system, templates, "First");
        var second = await CreateAsync(editor, system, templates, "Second");
        var third = await CreateAsync(editor, system, templates, "Third", new JsonObject { ["parentComponentId"] = first.Id(), ["sortOrder"] = 0 });

        var moved = await editor.Client.PostAsJsonAsync($"/api/v1/components/{second.Id()}/move", new { parentComponentId = first.Id(), sortOrder = 1, concurrencyStamp = second.Stamp() });
        var stale = await editor.Client.PostAsJsonAsync($"/api/v1/components/{second.Id()}/move", new { parentComponentId = (Guid?)null, sortOrder = 0, concurrencyStamp = second.Stamp() });
        var tooDeep = await editor.Client.PostAsJsonAsync($"/api/v1/components/{first.Id()}/move", new { parentComponentId = third.Id(), sortOrder = 0, concurrencyStamp = first.Stamp() });

        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        var movedRecord = await moved.JsonAsync();
        Assert.Equal(first.Id(), movedRecord["parentComponentId"]!.GetValue<Guid>());
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal(movedRecord.Stamp(), (await stale.JsonAsync())["currentConcurrencyStamp"]!.GetValue<Guid>());
        Assert.Equal([DepthMessage], (await tooDeep.ErrorsAsync())["parentComponentId"]);
    }

    [Fact]
    public async Task A_move_without_a_stamp_is_a_bad_request()
    {
        var (editor, system, templates) = await SystemAsync();
        var component = await CreateAsync(editor, system, templates, "Unstamped");

        var response = await editor.Client.PostAsJsonAsync($"/api/v1/components/{component.Id()}/move", new { parentComponentId = (Guid?)null, sortOrder = 2 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Systems_and_components_are_not_found_through_each_others_routes()
    {
        var (editor, system, templates) = await SystemAsync();
        var component = await CreateAsync(editor, system, templates, "Kind check");

        Assert.Equal("This system does not exist.", await (await editor.Client.GetAsync($"/api/v1/systems/{component.Id()}")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This component does not exist.", await (await editor.Client.GetAsync($"/api/v1/components/{system.Id()}")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This system does not exist.", await (await editor.Client.GetAsync($"/api/v1/systems/{Guid.NewGuid()}/components")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This system does not exist.", await (await editor.Client.PostAsJsonAsync($"/api/v1/systems/{component.Id()}/components", NewComponent(templates, "Orphan"))).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Saving_archiving_or_moving_an_unknown_component_is_404()
    {
        var (editor, system, templates) = await SystemAsync();
        var component = await CreateAsync(editor, system, templates, "Template for the request");
        var unknown = Guid.NewGuid();

        Assert.Equal("This component does not exist.", await (await editor.Client.PutAsJsonAsync($"/api/v1/components/{unknown}", RecordApi.UpdateOf(component))).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This component does not exist.", await (await editor.Client.DeleteAsync($"/api/v1/components/{unknown}")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This component does not exist.", await (await editor.Client.PostAsJsonAsync($"/api/v1/components/{unknown}/move", new { parentComponentId = (Guid?)null, sortOrder = 0, concurrencyStamp = component.Stamp() })).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Archiving_a_component_archives_its_sub_components()
    {
        var (editor, system, templates) = await SystemAsync();
        var parent = await CreateAsync(editor, system, templates, "Archived parent");
        var child = await CreateAsync(editor, system, templates, "Archived child", new JsonObject { ["parentComponentId"] = parent.Id(), ["sortOrder"] = 0 });

        var archived = await (await editor.Client.DeleteAsync($"/api/v1/components/{parent.Id()}")).JsonAsync();

        Assert.True(archived["isArchived"]!.GetValue<bool>());
        Assert.Equal([child.Id()], archived["components"]!.AsArray().Select(n => n!.Id()));
        Assert.Empty((await editor.Client.GetFromJsonAsync<JsonArray>($"/api/v1/systems/{system.Id()}/components"))!);
        var withArchived = await editor.Client.GetFromJsonAsync<JsonArray>($"/api/v1/systems/{system.Id()}/components?includeArchived=true");
        Assert.True(withArchived!.Single()!["children"]![0]!["isArchived"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Restoring_a_component_brings_back_the_sub_components_archived_with_it()
    {
        var (editor, system, templates) = await SystemAsync();
        var parent = await CreateAsync(editor, system, templates, "Restored parent");
        var child = await CreateAsync(editor, system, templates, "Restored child", new JsonObject { ["parentComponentId"] = parent.Id(), ["sortOrder"] = 0 });
        await editor.Client.DeleteAsync($"/api/v1/components/{parent.Id()}");

        var response = await editor.Client.PostAsync($"/api/v1/records/{parent.Id()}/restore", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("component", (await response.JsonAsync())["kind"]!.GetValue<string>());
        var tree = await editor.Client.GetFromJsonAsync<JsonArray>($"/api/v1/systems/{system.Id()}/components");
        Assert.Equal([child.Id()], tree!.Single()!["children"]!.AsArray().Select(n => n!.Id()));
    }

    [Fact]
    public async Task An_archived_system_takes_no_new_components()
    {
        var (editor, system, templates) = await SystemAsync();
        await editor.Client.DeleteAsync($"/api/v1/systems/{system.Id()}");

        var response = await editor.Client.PostAsJsonAsync($"/api/v1/systems/{system.Id()}/components", NewComponent(templates, "Too late"));

        Assert.Equal("This system is archived. Restore it before adding components.", await response.ProblemTitleAsync(HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Readers_read_components_but_cannot_change_them()
    {
        var (editor, system, templates) = await SystemAsync();
        var component = await CreateAsync(editor, system, templates, "Read only");
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        Assert.Equal(HttpStatusCode.OK, (await reader.Client.GetAsync($"/api/v1/components/{component.Id()}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await reader.Client.GetAsync($"/api/v1/systems/{system.Id()}/components")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.PostAsJsonAsync($"/api/v1/systems/{system.Id()}/components", NewComponent(templates, "No"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.PutAsJsonAsync($"/api/v1/components/{component.Id()}", RecordApi.UpdateOf(component))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.DeleteAsync($"/api/v1/components/{component.Id()}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.PostAsJsonAsync($"/api/v1/components/{component.Id()}/move", new { parentComponentId = (Guid?)null, sortOrder = 0, concurrencyStamp = component.Stamp() })).StatusCode);
    }

    [Fact]
    public async Task Every_component_change_needs_the_antiforgery_token()
    {
        var (editor, system, templates) = await SystemAsync();
        var component = await CreateAsync(editor, system, templates, "No token");
        editor.SendXsrfHeader = false;

        Assert.Equal(AntiforgeryMiddleware.Title, await (await editor.Client.PostAsJsonAsync($"/api/v1/systems/{system.Id()}/components", NewComponent(templates, "Refused"))).ProblemTitleAsync(HttpStatusCode.BadRequest));
        Assert.Equal(AntiforgeryMiddleware.Title, await (await editor.Client.PutAsJsonAsync($"/api/v1/components/{component.Id()}", RecordApi.UpdateOf(component))).ProblemTitleAsync(HttpStatusCode.BadRequest));
        Assert.Equal(AntiforgeryMiddleware.Title, await (await editor.Client.DeleteAsync($"/api/v1/components/{component.Id()}")).ProblemTitleAsync(HttpStatusCode.BadRequest));
        Assert.Equal(AntiforgeryMiddleware.Title, await (await editor.Client.PostAsJsonAsync($"/api/v1/components/{component.Id()}/move", new { parentComponentId = (Guid?)null, sortOrder = 1, concurrencyStamp = component.Stamp() })).ProblemTitleAsync(HttpStatusCode.BadRequest));
    }

    private static JsonObject NewComponent(SeededTemplates templates, string name) => new() { ["name"] = name, ["templateId"] = templates.Component };

    private static async Task<JsonObject> CreateAsync(ApiSession editor, JsonObject system, SeededTemplates templates, string name, JsonObject? placement = null)
    {
        var body = NewComponent(templates, name);
        if (placement is not null)
        {
            body["placement"] = placement;
        }

        var response = await editor.Client.PostAsJsonAsync($"/api/v1/systems/{system.Id()}/components", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.JsonAsync();
    }

    private async Task<(ApiSession Editor, JsonObject System, SeededTemplates Templates)> SystemAsync()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        return (editor, await editor.CreateSystemAsync(templates.System), templates);
    }
}
