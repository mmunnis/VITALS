using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class TemplateDraftEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task A_new_template_starts_as_a_draft_nobody_can_choose_until_it_is_published()
    {
        await factory.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(factory);
        var name = RecordApi.UniqueName("Cloud Service");

        var response = await admin.Client.PostAsJsonAsync("/api/v1/templates/drafts", new { name, appliesTo = "system" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var editor = await response.JsonAsync();
        var id = editor["template"]!.Id();
        Assert.Equal($"/api/v1/templates/{id}/draft", response.Headers.Location?.OriginalString);
        Assert.Equal((0, 0), (editor["template"]!["currentVersion"]!.GetValue<int>(), editor["baseVersion"]!.GetValue<int>()));
        Assert.Null(editor["base"]);
        Assert.Equal(["longDescription", "environments", "supportContacts", "certificates", "secrets"], editor["draft"]!["fields"]!.AsArray().Select(f => f!["key"]!.GetValue<string>()));
        Assert.Empty(editor["draft"]!["problems"]!.AsArray());
        Assert.DoesNotContain((await admin.Client.GetFromJsonAsync<JsonArray>("/api/v1/templates?includeArchived=true"))!, t => t!.Id() == id);
        Assert.Equal("This template isn't published yet.", await (await admin.Client.GetAsync($"/api/v1/templates/{id}")).ProblemTitleAsync(HttpStatusCode.NotFound));
        var system = await admin.Client.PostAsJsonAsync("/api/v1/systems", RecordApi.NewSystem(id));
        Assert.Equal("This template isn't published yet. Choose another template.", await system.ProblemTitleAsync(HttpStatusCode.Conflict));
        var taken = await admin.Client.PostAsJsonAsync("/api/v1/templates/drafts", new { name = name.ToLowerInvariant(), appliesTo = "component" });
        Assert.Equal([$"An active template is already called {name}. Choose another name."], (await taken.ErrorsAsync())["name"]);
    }

    [Fact]
    public async Task A_draft_saves_as_it_is_with_its_problems_and_each_save_checks_the_stamp()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var id = await NewTemplateAsync(admin);
        var opened = await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/templates/{id}/draft");
        var stamp = opened!["draft"]!.Stamp();
        var body = Draft(opened, stamp);
        body["fields"]!.AsArray().Add(new JsonObject { ["key"] = "licenseCount", ["section"] = "overview", ["label"] = "License count", ["type"] = "number", ["settings"] = new JsonObject { ["min"] = 5000, ["max"] = 2000 } });

        var saved = await admin.Client.PutAsJsonAsync($"/api/v1/templates/{id}/draft", body);
        var stale = await admin.Client.PutAsJsonAsync($"/api/v1/templates/{id}/draft", body);

        var draft = (await saved.JsonAsync())["draft"]!;
        Assert.NotEqual(stamp, draft.Stamp());
        Assert.Equal("""[{"path":"fields[5].settings.min","message":"The minimum must not be greater than the maximum."}]""", draft["problems"]!.ToJsonString());
        var problem = await stale.ProblemAsync(HttpStatusCode.Conflict);
        Assert.Equal(draft.Stamp(), problem["currentConcurrencyStamp"]!.GetValue<Guid>());
        Assert.StartsWith("Administrator changed this draft since you read it", problem["title"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_published_template_gets_a_draft_at_its_first_save_and_loses_it_when_discarded()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var created = await (await admin.Client.PostAsJsonAsync("/api/v1/templates", new
        {
            name = RecordApi.UniqueName("Vended System"),
            appliesTo = "system",
            sections = new[] { new { key = "vendor", title = "Vendor", order = 40 } },
            fields = new[] { new { key = "vendorName", section = "vendor", label = "Vendor name", type = "text", order = 10 } },
        })).JsonAsync();
        var id = created.Id();
        var opened = await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/templates/{id}/draft");

        var started = await (await admin.Client.PutAsJsonAsync($"/api/v1/templates/{id}/draft", Draft(opened!, null, fromBase: true))).JsonAsync();
        var stale = await admin.Client.DeleteAsync($"/api/v1/templates/{id}/draft?concurrencyStamp={Guid.NewGuid()}");
        var discarded = await admin.Client.DeleteAsync($"/api/v1/templates/{id}/draft?concurrencyStamp={started["draft"]!.Stamp()}");

        Assert.Null(opened!["draft"]);
        Assert.Equal(1, opened["baseVersion"]!.GetValue<int>());
        Assert.Equal(["vendorName", "longDescription", "environments", "supportContacts"], opened["base"]!["fields"]!.AsArray().Select(f => f!["key"]!.GetValue<string>()));
        Assert.Contains(opened["publishedFields"]!.AsArray(), f => f!["key"]!.GetValue<string>() == "vendorName" && f["since"]!.GetValue<int>() == 1);
        Assert.Equal(1, started["draft"]!["baseVersion"]!.GetValue<int>());
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, discarded.StatusCode);
        Assert.Null((await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/templates/{id}/draft"))!["draft"]);
        var audit = await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?entityType=TemplateDraft&entityId={id}");
        Assert.Equal("delete", Assert.Single(audit!["items"]!.AsArray())!["action"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_discarded_draft_reads_as_itself_in_activity_and_on_the_overview()
    {
        var fresh = factory.With();
        var admin = await ApiSession.AdminAsync(fresh);
        var me = await admin.Client.GetFromJsonAsync<MeResponse>("/api/v1/me");
        var created = await (await admin.Client.PostAsJsonAsync("/api/v1/templates", new { name = "Vended System", appliesTo = "system" })).JsonAsync();
        var opened = await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/templates/{created.Id()}/draft");
        var started = await (await admin.Client.PutAsJsonAsync($"/api/v1/templates/{created.Id()}/draft", Draft(opened!, null, fromBase: true))).JsonAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await admin.Client.DeleteAsync($"/api/v1/templates/{created.Id()}/draft?concurrencyStamp={started["draft"]!.Stamp()}")).StatusCode);

        var activity = await admin.Client.GetFromJsonAsync<JsonArray>($"/api/v1/users/{me!.Id}/activity");
        var overview = await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/admin/overview");

        var latest = activity![0]!;
        Assert.Equal(("delete", "TemplateDraft", "Vended System", created.Id().ToString()), (latest["action"]!.GetValue<string>(), latest["entityType"]!.GetValue<string>(), latest["subject"]!.GetValue<string>(), latest["subjectKey"]!.GetValue<string>()));
        Assert.Equal("Vended System’s draft was discarded", overview!["templates"]!["lastChange"]!["what"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_published_draft_is_the_next_version_and_records_offer_the_update()
    {
        await factory.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(factory);
        var id = await NewTemplateAsync(admin);
        var opened = await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/templates/{id}/draft");
        var first = await admin.Client.PostAsJsonAsync($"/api/v1/templates/{id}/draft/publish", new { concurrencyStamp = opened!["draft"]!.Stamp() });
        var system = await admin.CreateSystemAsync(id);
        var v1 = await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/templates/{id}/draft");
        var body = Draft(v1!, null, fromBase: true);
        body["fields"]!.AsArray().Add(new JsonObject { ["key"] = "escalationPath", ["section"] = "overview", ["label"] = "Escalation path", ["type"] = "text", ["order"] = 20 });
        var started = await (await admin.Client.PutAsJsonAsync($"/api/v1/templates/{id}/draft", body)).JsonAsync();

        var second = await admin.Client.PostAsJsonAsync($"/api/v1/templates/{id}/draft/publish", new { concurrencyStamp = started["draft"]!.Stamp() });

        Assert.Equal(1, (await first.JsonAsync())["currentVersion"]!.GetValue<int>());
        var template = await second.JsonAsync();
        Assert.Equal(2, template["currentVersion"]!.GetValue<int>());
        Assert.Contains(template["fields"]!.AsArray(), f => f!["key"]!.GetValue<string>() == "escalationPath");
        var record = await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems/{system.Id()}");
        Assert.Equal((1, 2), (record!["templateVersion"]!.GetValue<int>(), record["templateCurrentVersion"]!.GetValue<int>()));
        Assert.Null((await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/templates/{id}/draft"))!["draft"]);
        var audit = await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?action=publish&entityId={id}");
        Assert.Equal(["Template", "Template", "TemplateDraft", "TemplateDraft"], audit!["items"]!.AsArray().Select(e => e!["entityType"]!.GetValue<string>()).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Publishing_is_refused_with_problems_or_when_someone_published_first()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var created = await (await admin.Client.PostAsJsonAsync("/api/v1/templates", new { name = RecordApi.UniqueName("Vended System"), appliesTo = "system" })).JsonAsync();
        var id = created.Id();
        var opened = await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/templates/{id}/draft");
        var body = Draft(opened!, null, fromBase: true);
        body["fields"]!.AsArray().Add(new JsonObject { ["key"] = "licenseCount", ["section"] = "overview", ["label"] = "License count", ["type"] = "number", ["settings"] = new JsonObject { ["min"] = 5, ["max"] = 2 } });
        var draft = (await (await admin.Client.PutAsJsonAsync($"/api/v1/templates/{id}/draft", body)).JsonAsync())["draft"]!;

        var problems = await admin.Client.PostAsJsonAsync($"/api/v1/templates/{id}/draft/publish", new { concurrencyStamp = draft.Stamp() });
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.PutAsJsonAsync($"/api/v1/templates/{id}", new { expectedVersion = 1, sections = Array.Empty<object>(), fields = Array.Empty<object>() })).StatusCode);
        var meanwhile = await admin.Client.PostAsJsonAsync($"/api/v1/templates/{id}/draft/publish", new { concurrencyStamp = draft.Stamp() });

        Assert.Equal(["fields[3].settings.min"], (await problems.ErrorsAsync()).Keys);
        var conflict = await meanwhile.ProblemAsync(HttpStatusCode.Conflict);
        Assert.Equal(2, conflict["currentVersion"]!.GetValue<int>());
        Assert.StartsWith("Administrator published version 2 since this draft was started", conflict["title"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_version_someone_published_meanwhile_is_brought_in_and_the_draft_publishes_after_it()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var created = await (await admin.Client.PostAsJsonAsync("/api/v1/templates", new { name = RecordApi.UniqueName("Vended System"), appliesTo = "system" })).JsonAsync();
        var id = created.Id();
        var opened = await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/templates/{id}/draft");
        var body = Draft(opened!, null, fromBase: true);
        body["fields"]!.AsArray().Add(new JsonObject { ["key"] = "escalationPath", ["section"] = "overview", ["label"] = "Escalation path", ["type"] = "text", ["order"] = 20 });
        var draft = (await (await admin.Client.PutAsJsonAsync($"/api/v1/templates/{id}/draft", body)).JsonAsync())["draft"]!;
        var theirs = new { expectedVersion = 1, sections = Array.Empty<object>(), fields = new[] { new { key = "dataClassification", section = "overview", label = "Data classification", type = "text", order = 30 } } };
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.PutAsJsonAsync($"/api/v1/templates/{id}", theirs)).StatusCode);

        var reviewedOlder = await admin.Client.PostAsJsonAsync($"/api/v1/templates/{id}/draft/bring-in", new { concurrencyStamp = draft.Stamp(), version = 1 });
        var brought = await admin.Client.PostAsJsonAsync($"/api/v1/templates/{id}/draft/bring-in", new { concurrencyStamp = draft.Stamp(), version = 2 });
        var editor = await brought.JsonAsync();
        var published = await admin.Client.PostAsJsonAsync($"/api/v1/templates/{id}/draft/publish", new { concurrencyStamp = editor["draft"]!.Stamp() });

        Assert.Equal(2, (await reviewedOlder.ProblemAsync(HttpStatusCode.Conflict))["currentVersion"]!.GetValue<int>());
        Assert.Equal(2, editor["draft"]!["baseVersion"]!.GetValue<int>());
        Assert.Equal(["escalationPath", "dataClassification"], editor["draft"]!["fields"]!.AsArray().Select(f => f!["key"]!.GetValue<string>()).Where(k => k is "escalationPath" or "dataClassification"));
        Assert.Equal(3, (await published.JsonAsync())["currentVersion"]!.GetValue<int>());
    }

    [Fact]
    public async Task The_review_shows_what_publishing_does_to_the_records()
    {
        await factory.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(factory);
        var created = await (await admin.Client.PostAsJsonAsync("/api/v1/templates", new
        {
            name = RecordApi.UniqueName("Vended System"),
            appliesTo = "system",
            sections = new[] { new { key = "vendor", title = "Vendor", order = 40 } },
            fields = new[] { new { key = "notes", section = "vendor", label = "Notes", type = "text", order = 10 } },
        })).JsonAsync();
        var id = created.Id();
        var system = RecordApi.NewSystem(id, RecordApi.UniqueName("Harbor HR"));
        system["values"] = new JsonObject { ["notes"] = "Kept as its own field." };
        var harbor = await (await admin.Client.PostAsJsonAsync("/api/v1/systems", system)).JsonAsync();
        var opened = await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/templates/{id}/draft");
        var body = Draft(opened!, null, fromBase: true);
        body["fields"] = new JsonArray(body["fields"]!.AsArray().Where(f => f!["key"]!.GetValue<string>() != "notes").Select(f => f!.DeepClone()).ToArray());
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.PutAsJsonAsync($"/api/v1/templates/{id}/draft", body)).StatusCode);

        var review = await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/templates/{id}/draft/review");
        var none = await admin.Client.GetAsync($"/api/v1/templates/{(await NewTemplateAsync(admin))}/draft/review");

        Assert.Equal((1, 2), (review!["fromVersion"]!.GetValue<int>(), review["toVersion"]!.GetValue<int>()));
        Assert.Null(review["newer"]);
        var notes = Assert.Single(review["fields"]!.AsArray())!;
        Assert.Equal(("notes", 1), (notes["key"]!.GetValue<string>(), notes["withValueCount"]!.GetValue<int>()));
        Assert.Equal(harbor.Id(), notes["withValue"]![0]!.Id());
        Assert.Equal(HttpStatusCode.OK, none.StatusCode);
        Assert.Equal(0, (await none.JsonAsync())["fromVersion"]!.GetValue<int>());
    }

    [Fact]
    public async Task Only_administrators_see_and_change_drafts()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var id = await NewTemplateAsync(admin);
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);

        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.GetAsync($"/api/v1/templates/{id}/draft")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.GetAsync($"/api/v1/templates/{id}/draft/review")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.PutAsJsonAsync($"/api/v1/templates/{id}/draft", new { sections = Array.Empty<object>(), fields = Array.Empty<object>() })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.DeleteAsync($"/api/v1/templates/{id}/draft?concurrencyStamp={Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.PostAsJsonAsync("/api/v1/templates/drafts", new { name = "Mine", appliesTo = "system" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.PostAsJsonAsync($"/api/v1/templates/{id}/draft/publish", new { concurrencyStamp = Guid.NewGuid() })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.PostAsJsonAsync($"/api/v1/templates/{id}/draft/bring-in", new { concurrencyStamp = Guid.NewGuid(), version = 1 })).StatusCode);
    }

    [Fact]
    public async Task A_draft_with_a_repeated_settings_key_or_unknown_template_is_refused()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var id = await NewTemplateAsync(admin);
        var opened = await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/templates/{id}/draft");
        var repeated = Draft(opened!, opened!["draft"]!.Stamp()).ToJsonString()
            .Replace("\"itemType\":\"certificate\"", "\"itemType\":\"certificate\",\"itemType\":\"secret\"", StringComparison.Ordinal);

        var errors = await (await admin.Client.PutAsync($"/api/v1/templates/{id}/draft", RecordApi.RawJson(repeated))).ErrorsAsync();
        var missing = await admin.Client.GetAsync($"/api/v1/templates/{Guid.NewGuid()}/draft");

        Assert.Equal(["fields[3].settings"], errors.Keys);
        Assert.Equal("This template does not exist.", await missing.ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task A_first_save_says_which_version_it_starts_from()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var id = await NewTemplateAsync(admin);
        var opened = await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/templates/{id}/draft");
        var body = Draft(opened!, null);
        body.Remove("baseVersion");

        var errors = await (await admin.Client.PutAsJsonAsync($"/api/v1/templates/{id}/draft", body)).ErrorsAsync();

        Assert.Equal(["Say which version the draft starts from (baseVersion)."], errors["baseVersion"]);
    }

    [Fact]
    public async Task Templates_not_yet_published_are_left_out_of_searches_and_the_overview()
    {
        var fresh = factory.With();
        await fresh.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(fresh);
        var before = await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/admin/overview");
        Assert.Equal(HttpStatusCode.Created, (await admin.Client.PostAsJsonAsync("/api/v1/templates/drafts", new { name = "Cloud Service", appliesTo = "system" })).StatusCode);

        var search = await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=cloud");
        var after = await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/admin/overview");

        Assert.DoesNotContain(search!["counts"]!["template"]!.AsArray(), c => c!["label"]!.GetValue<string>() == "Cloud Service");
        Assert.Equal(before!["templates"]!["templates"]!.GetValue<int>(), after!["templates"]!["templates"]!.GetValue<int>());
    }

    private static async Task<Guid> NewTemplateAsync(ApiSession admin)
    {
        var response = await admin.Client.PostAsJsonAsync("/api/v1/templates/drafts", new { name = RecordApi.UniqueName("Cloud Service"), appliesTo = "system" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.JsonAsync())["template"]!.Id();
    }

    /// <summary>What the editor saves: the draft's definition (or the base version's, to start one) and the stamp it read.</summary>
    private static JsonObject Draft(JsonObject editor, Guid? stamp, bool fromBase = false)
    {
        var source = fromBase ? editor["base"]! : editor["draft"]!;
        return new JsonObject
        {
            ["concurrencyStamp"] = stamp,
            ["baseVersion"] = editor["baseVersion"]!.GetValue<int>(),
            ["sections"] = source["sections"]!.DeepClone(),
            ["fields"] = source["fields"]!.DeepClone(),
        };
    }
}
