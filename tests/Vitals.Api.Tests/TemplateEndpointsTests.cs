using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class TemplateEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task Administrators_create_templates_that_readers_can_read()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var response = await admin.Client.PostAsJsonAsync("/api/v1/templates", NewTemplate(RecordApi.UniqueName("Developed System")));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var template = await response.JsonAsync();
        Assert.Equal($"/api/v1/templates/{template.Id()}", response.Headers.Location?.OriginalString);
        Assert.Equal("system", template["appliesTo"]!.GetValue<string>());
        Assert.Equal(1, template["currentVersion"]!.GetValue<int>());
        Assert.Equal(["repositories"], template["fields"]!.AsArray().Select(f => f!["key"]!.GetValue<string>()));
        Assert.Equal(template.ToJsonString(), (await reader.Client.GetFromJsonAsync<JsonObject>($"/api/v1/templates/{template.Id()}"))!.ToJsonString());
        var listed = await reader.Client.GetFromJsonAsync<JsonArray>("/api/v1/templates");
        Assert.Contains(listed!, t => t!.Id() == template.Id());
        var version = await reader.Client.GetFromJsonAsync<JsonObject>($"/api/v1/templates/{template.Id()}/versions/1");
        Assert.Equal(1, version!["version"]!.GetValue<int>());
        Assert.Equal("build", version["sections"]![0]!["key"]!.GetValue<string>());
    }

    [Fact]
    public async Task Definition_errors_come_back_at_the_documented_paths()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var body = NewTemplate(" ");
        body["sections"]![0]!["key"] = "Build Section";
        body["fields"]!.AsArray().Add(new JsonObject { ["key"] = "owner", ["section"] = "overview", ["label"] = "Owner", ["type"] = "person" });

        var errors = await (await admin.Client.PostAsJsonAsync("/api/v1/templates", body)).ErrorsAsync();

        Assert.Equal(["Enter a name."], errors["name"]);
        Assert.True(errors.ContainsKey("sections[0].key"));
        Assert.Equal(["Unknown field type 'person'."], errors["fields[1].type"]);
    }

    [Fact]
    public async Task A_duplicate_name_is_a_conflict_and_a_repeated_settings_key_is_refused()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var template = await CreateAsync(admin);
        var repeated = NewTemplate(RecordApi.UniqueName("Repeated")).ToJsonString()
            .Replace("\"itemType\":\"url\"", "\"itemType\":\"url\",\"itemType\":\"text\"", StringComparison.Ordinal);

        var duplicate = await admin.Client.PostAsJsonAsync("/api/v1/templates", NewTemplate(template["name"]!.GetValue<string>().ToLowerInvariant()));
        var errors = await (await admin.Client.PostAsync("/api/v1/templates", RecordApi.RawJson(repeated))).ErrorsAsync();

        Assert.Equal($"A template named {template["name"]} already exists.", await duplicate.ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Contains("\"itemType\":\"text\"", repeated, StringComparison.Ordinal);
        Assert.Equal(["fields[0].settings"], errors.Keys);
    }

    [Fact]
    public async Task A_definition_comes_back_exactly_as_it_was_sent()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var body = NewTemplate(RecordApi.UniqueName("Round trip"));
        var fields = new JsonArray(
            new JsonObject
            {
                ["key"] = "vendorName",
                ["section"] = "build",
                ["label"] = "Vendor name",
                ["type"] = "text",
                ["settings"] = new JsonObject { ["maxLength"] = 50 },
                ["help"] = "As written on the contract.",
                ["required"] = true,
                ["order"] = 15,
                ["pinned"] = true,
            },
            new JsonObject
            {
                ["key"] = "repositories",
                ["section"] = "build",
                ["label"] = "Repositories",
                ["type"] = "list",
                ["settings"] = new JsonObject { ["itemType"] = "url" },
                ["help"] = null,
                ["required"] = false,
                ["order"] = 10,
                ["pinned"] = false,
            });
        body["fields"] = fields.DeepClone();

        var created = await (await admin.Client.PostAsJsonAsync("/api/v1/templates", body)).JsonAsync();
        var read = await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/templates/{created.Id()}");
        var edit = UpdateOf(created);
        var saved = await (await admin.Client.PutAsJsonAsync($"/api/v1/templates/{created.Id()}", edit)).JsonAsync();
        var version = await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/templates/{created.Id()}/versions/2");

        Assert.True(JsonNode.DeepEquals(fields, created["fields"]), created["fields"]!.ToJsonString());
        Assert.True(JsonNode.DeepEquals(fields, read!["fields"]));
        Assert.True(JsonNode.DeepEquals(fields, saved["fields"]));
        Assert.True(JsonNode.DeepEquals(fields, version!["fields"]));
    }

    [Fact]
    public async Task A_new_version_needs_the_version_it_was_edited_from()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var template = await CreateAsync(admin);
        var edit = UpdateOf(template);
        edit["fields"]!.AsArray().Add(new JsonObject { ["key"] = "buildNotes", ["section"] = "build", ["label"] = "Build notes", ["type"] = "richText", ["order"] = 20 });

        var saved = await admin.Client.PutAsJsonAsync($"/api/v1/templates/{template.Id()}", edit);
        var stale = await admin.Client.PutAsJsonAsync($"/api/v1/templates/{template.Id()}", edit);

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(2, (await saved.JsonAsync())["currentVersion"]!.GetValue<int>());
        var problem = await stale.ProblemAsync(HttpStatusCode.Conflict);
        Assert.Equal("Someone else saved version 2 of this template. Reload it and make your changes again.", problem["title"]!.GetValue<string>());
        Assert.Equal(2, problem["currentVersion"]!.GetValue<long>());
        var first = await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/templates/{template.Id()}/versions/1");
        Assert.Single(first!["fields"]!.AsArray());
    }

    [Fact]
    public async Task A_new_version_cannot_change_the_type_of_a_field()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var template = await CreateAsync(admin);
        var edit = UpdateOf(template);
        edit["fields"]![0]!["type"] = "text";
        edit["fields"]![0]!["settings"] = null;

        var errors = await (await admin.Client.PutAsJsonAsync($"/api/v1/templates/{template.Id()}", edit)).ErrorsAsync();

        Assert.Equal(["Add a new field instead of changing the type of an existing one."], errors["fields[0].type"]);
    }

    [Theory]
    [InlineData("expectedVersion")]
    [InlineData("sections")]
    [InlineData("fields")]
    public async Task A_new_version_that_leaves_out_a_member_is_a_bad_request(string member)
    {
        var admin = await ApiSession.AdminAsync(factory);
        var template = await CreateAsync(admin);
        var edit = UpdateOf(template);
        edit.Remove(member);

        var response = await admin.Client.PutAsJsonAsync($"/api/v1/templates/{template.Id()}", edit);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_new_version_with_null_sections_is_refused_at_sections()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var template = await CreateAsync(admin);
        var edit = UpdateOf(template);
        edit["sections"] = null;

        var errors = await (await admin.Client.PutAsJsonAsync($"/api/v1/templates/{template.Id()}", edit)).ErrorsAsync();

        Assert.Equal(["sections"], errors.Keys);
    }

    [Fact]
    public async Task A_template_in_use_cannot_be_archived_and_an_unused_one_can()
    {
        await factory.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(factory);
        var used = await CreateAsync(admin);
        await admin.CreateSystemAsync(used.Id());
        var unused = await CreateAsync(admin);

        var inUse = await admin.Client.DeleteAsync($"/api/v1/templates/{used.Id()}");
        var archived = await admin.Client.DeleteAsync($"/api/v1/templates/{unused.Id()}");

        Assert.Equal("This template is used by 1 record, so it can't be archived.", await inUse.ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal(HttpStatusCode.OK, archived.StatusCode);
        Assert.True((await archived.JsonAsync())["isArchived"]!.GetValue<bool>());
        Assert.DoesNotContain((await admin.Client.GetFromJsonAsync<JsonArray>("/api/v1/templates"))!, t => t!.Id() == unused.Id());
        Assert.Contains((await admin.Client.GetFromJsonAsync<JsonArray>("/api/v1/templates?includeArchived=true"))!, t => t!.Id() == unused.Id());
    }

    [Fact]
    public async Task Unknown_templates_and_versions_are_404()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var template = await CreateAsync(admin);

        Assert.Equal("This template does not exist.", await (await admin.Client.GetAsync($"/api/v1/templates/{Guid.NewGuid()}")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This template version does not exist.", await (await admin.Client.GetAsync($"/api/v1/templates/{template.Id()}/versions/9")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This template does not exist.", await (await admin.Client.PutAsJsonAsync($"/api/v1/templates/{Guid.NewGuid()}", UpdateOf(template))).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Archiving_an_unknown_template_is_404()
    {
        var admin = await ApiSession.AdminAsync(factory);

        var response = await admin.Client.DeleteAsync($"/api/v1/templates/{Guid.NewGuid()}");

        Assert.Equal("This template does not exist.", await response.ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task An_archived_template_cannot_get_a_new_version()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var template = await CreateAsync(admin);
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.DeleteAsync($"/api/v1/templates/{template.Id()}")).StatusCode);

        var response = await admin.Client.PutAsJsonAsync($"/api/v1/templates/{template.Id()}", UpdateOf(template));

        var problem = await response.ProblemAsync(HttpStatusCode.Conflict);
        Assert.Equal("This template is archived, so it can't be changed.", problem["title"]!.GetValue<string>());
        Assert.False(problem.ContainsKey("currentVersion"));
    }

    [Fact]
    public async Task Editors_cannot_change_templates()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var template = await CreateAsync(admin);
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);

        Assert.Equal(HttpStatusCode.OK, (await editor.Client.GetAsync($"/api/v1/templates/{template.Id()}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.PostAsJsonAsync("/api/v1/templates", NewTemplate(RecordApi.UniqueName("Editor template")))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.PutAsJsonAsync($"/api/v1/templates/{template.Id()}", UpdateOf(template))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.DeleteAsync($"/api/v1/templates/{template.Id()}")).StatusCode);
    }

    [Fact]
    public async Task Saving_a_template_needs_the_antiforgery_token()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var template = await CreateAsync(admin);
        admin.SendXsrfHeader = false;

        var response = await admin.Client.PutAsJsonAsync($"/api/v1/templates/{template.Id()}", UpdateOf(template));

        Assert.Equal(AntiforgeryMiddleware.Title, await response.ProblemTitleAsync(HttpStatusCode.BadRequest));
    }

    private static JsonObject NewTemplate(string name) => new()
    {
        ["name"] = name,
        ["appliesTo"] = "system",
        ["description"] = "Systems built in house.",
        ["sections"] = new JsonArray(new JsonObject { ["key"] = "build", ["title"] = "Build and deploy", ["order"] = 40 }),
        ["fields"] = new JsonArray(new JsonObject
        {
            ["key"] = "repositories",
            ["section"] = "build",
            ["label"] = "Repositories",
            ["type"] = "list",
            ["settings"] = new JsonObject { ["itemType"] = "url" },
            ["order"] = 10,
        }),
    };

    /// <summary>What the template editor sends back: the definition it read and the version it read.</summary>
    private static JsonObject UpdateOf(JsonObject template) => new()
    {
        ["expectedVersion"] = template["currentVersion"]!.GetValue<int>(),
        ["sections"] = template["sections"]!.DeepClone(),
        ["fields"] = template["fields"]!.DeepClone(),
    };

    private static async Task<JsonObject> CreateAsync(ApiSession admin)
    {
        var response = await admin.Client.PostAsJsonAsync("/api/v1/templates", NewTemplate(RecordApi.UniqueName("Developed System")));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.JsonAsync();
    }
}
