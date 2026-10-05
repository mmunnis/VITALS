using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class KnowledgeEntryEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task An_entry_is_filed_on_a_record_with_the_next_number()
    {
        var (editor, system) = await SystemAsync();

        var first = await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/knowledge-entries", NewEntry("Payroll export fails"));
        var second = await CreateAsync(editor, system.Id(), "Roster sync is late");

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var entry = await first.JsonAsync();
        Assert.Equal($"/api/v1/knowledge-entries/{entry.Id()}", first.Headers.Location?.OriginalString);
        Assert.Matches("^KB-\\d{4}$", entry["displayNumber"]!.GetValue<string>());
        Assert.Equal(entry["number"]!.GetValue<long>() + 1, second["number"]!.GetValue<long>());
        Assert.Equal("system", entry["recordKind"]!.GetValue<string>());
        Assert.Equal(system["name"]!.GetValue<string>(), entry["recordName"]!.GetValue<string>());
        Assert.Equal("<p>Restart the export.</p>", entry["solution"]!.GetValue<string>());
        Assert.Equal(["payroll", "sftp"], entry["tags"]!.AsArray().Select(t => t!.GetValue<string>()));
        var record = await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems/{system.Id()}");
        Assert.Equal(2, record!["knowledgeEntryCount"]!.GetValue<int>());
        Assert.Equal(system.Stamp(), record.Stamp());
    }

    [Fact]
    public async Task A_systems_list_can_include_its_components_entries()
    {
        var (editor, system) = await SystemAsync();
        var templates = await factory.ReferenceDataAsync();
        var component = await (await editor.Client.PostAsJsonAsync($"/api/v1/systems/{system.Id()}/components", new { name = "Payroll export feed", templateId = templates.Component })).JsonAsync();
        var own = await CreateAsync(editor, system.Id(), "On the system");
        var onComponent = await CreateAsync(editor, component.Id(), "On the component");
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var systemOnly = await reader.Client.GetFromJsonAsync<JsonArray>($"/api/v1/records/{system.Id()}/knowledge-entries");
        var withComponents = await reader.Client.GetFromJsonAsync<JsonArray>($"/api/v1/records/{system.Id()}/knowledge-entries?includeComponents=true");

        Assert.Equal([own.Id()], systemOnly!.Select(e => e!.Id()));
        Assert.Equal([onComponent.Id(), own.Id()], withComponents!.Select(e => e!.Id()));
        Assert.Equal("component", withComponents![0]!["recordKind"]!.GetValue<string>());
        Assert.Equal("Payroll export feed", withComponents[0]!["recordName"]!.GetValue<string>());
    }

    [Fact]
    public async Task Readers_list_every_entry_newest_first_with_its_record_and_system()
    {
        var (editor, system) = await SystemAsync();
        var templates = await factory.ReferenceDataAsync();
        var component = await (await editor.Client.PostAsJsonAsync($"/api/v1/systems/{system.Id()}/components", new { name = "Payroll export feed", templateId = templates.Component })).JsonAsync();
        var title = RecordApi.UniqueName("Export");
        var older = await CreateAsync(editor, system.Id(), $"{title} on the system");
        var newer = await CreateAsync(editor, component.Id(), $"{title} on the component");
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var page = await reader.Client.GetFromJsonAsync<JsonObject>($"/api/v1/knowledge-entries?q={Uri.EscapeDataString(title.ToUpperInvariant())}&pageSize=10");
        var byNumber = await reader.Client.GetFromJsonAsync<JsonObject>($"/api/v1/knowledge-entries?q=kb-{newer["number"]!.GetValue<long>()}");

        Assert.Equal(2, page!["total"]!.GetValue<int>());
        var items = page["items"]!.AsArray();
        Assert.Equal([newer.Id(), older.Id()], items.Select(i => i!.Id()));
        Assert.Equal(newer["displayNumber"]!.GetValue<string>(), items[0]!["displayNumber"]!.GetValue<string>());
        Assert.Equal("component", items[0]!["recordKind"]!.GetValue<string>());
        Assert.Equal(component.Id(), items[0]!["recordId"]!.GetValue<Guid>());
        Assert.Equal("Payroll export feed", items[0]!["recordName"]!.GetValue<string>());
        Assert.Equal(system["name"]!.GetValue<string>(), items[0]!["systemName"]!.GetValue<string>());
        Assert.Null(items[1]!["systemName"]);
        Assert.Equal(["payroll", "sftp"], items[0]!["tags"]!.AsArray().Select(t => t!.GetValue<string>()));
        Assert.Contains(newer.Id(), byNumber!["items"]!.AsArray().Select(i => i!.Id()));
    }

    [Theory]
    [InlineData("\uFF13\uFF11")]
    [InlineData("\u0663\u0661")]
    [InlineData("KB-\uFF13\uFF11")]
    [InlineData("\u0967")]
    public async Task A_filter_of_digits_that_are_not_ASCII_is_an_ordinary_empty_search(string q)
    {
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var response = await reader.Client.GetAsync($"/api/v1/knowledge-entries?q={Uri.EscapeDataString(q)}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Bad_paging_and_an_overlong_filter_are_validation_problems()
    {
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var errors = await (await reader.Client.GetAsync($"/api/v1/knowledge-entries?page=0&pageSize=201&q={new string('x', 101)}")).ErrorsAsync();

        Assert.Equal(["Use a page number of 1 or more."], errors["page"]);
        Assert.Equal(["Use a page size from 1 to 200."], errors["pageSize"]);
        Assert.Equal(["Use at most 100 characters."], errors["q"]);
    }

    [Fact]
    public async Task Validation_errors_come_back_at_the_documented_paths()
    {
        var (editor, system) = await SystemAsync();

        var errors = await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/knowledge-entries", new
        {
            title = " ",
            solution = "",
            tags = new[] { "ok", new string('t', 101) },
        })).ErrorsAsync();

        Assert.Equal(["Enter a title."], errors["title"]);
        Assert.Equal(["Enter the solution."], errors["solution"]);
        Assert.Equal(["Use at most 100 characters."], errors["tags[1]"]);
    }

    [Fact]
    public async Task Saving_needs_the_current_stamp()
    {
        var (editor, system) = await SystemAsync();
        var entry = await CreateAsync(editor, system.Id(), "Certificate renewal");
        var update = UpdateOf(entry);
        update["title"] = "Certificate renewal steps";

        var saved = await editor.Client.PutAsJsonAsync($"/api/v1/knowledge-entries/{entry.Id()}", update);
        var stale = await editor.Client.PutAsJsonAsync($"/api/v1/knowledge-entries/{entry.Id()}", update);

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var savedEntry = await saved.JsonAsync();
        Assert.Equal("Certificate renewal steps", savedEntry["title"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        var problem = await stale.JsonAsync();
        Assert.Equal("Someone else changed this knowledge entry. Reload it and make your changes again.", problem["title"]!.GetValue<string>());
        Assert.Equal(savedEntry.Stamp(), problem["currentConcurrencyStamp"]!.GetValue<Guid>());
    }

    [Fact]
    public async Task Save_errors_come_back_at_the_documented_paths_and_an_unknown_entry_is_404()
    {
        var (editor, system) = await SystemAsync();
        var entry = await CreateAsync(editor, system.Id(), "Path check");
        var update = UpdateOf(entry);
        update["title"] = new string('t', 301);
        update["solution"] = null;

        var errors = await (await editor.Client.PutAsJsonAsync($"/api/v1/knowledge-entries/{entry.Id()}", update)).ErrorsAsync();
        var unknown = await editor.Client.PutAsJsonAsync($"/api/v1/knowledge-entries/{Guid.NewGuid()}", UpdateOf(entry));

        Assert.Equal(["Use at most 300 characters."], errors["title"]);
        Assert.Equal(["Enter the solution."], errors["solution"]);
        Assert.Equal("This knowledge entry does not exist.", await unknown.ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Theory]
    [InlineData("concurrencyStamp")]
    [InlineData("symptoms")]
    public async Task A_save_that_leaves_out_a_member_is_a_bad_request(string member)
    {
        var (editor, system) = await SystemAsync();
        var entry = await CreateAsync(editor, system.Id(), "Missing member");
        var update = UpdateOf(entry);
        update.Remove(member);

        Assert.Equal(HttpStatusCode.BadRequest, (await editor.Client.PutAsJsonAsync($"/api/v1/knowledge-entries/{entry.Id()}", update)).StatusCode);
    }

    [Fact]
    public async Task Deleting_an_entry_answers_204_and_it_is_gone()
    {
        var (editor, system) = await SystemAsync();
        var entry = await CreateAsync(editor, system.Id(), "Short lived");

        var deleted = await editor.Client.DeleteAsync($"/api/v1/knowledge-entries/{entry.Id()}");

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal("This knowledge entry does not exist.", await (await editor.Client.GetAsync($"/api/v1/knowledge-entries/{entry.Id()}")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This knowledge entry does not exist.", await (await editor.Client.DeleteAsync($"/api/v1/knowledge-entries/{entry.Id()}")).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task An_archived_record_takes_no_entry_changes_and_an_unknown_record_is_404()
    {
        var (editor, system) = await SystemAsync();
        await editor.Client.DeleteAsync($"/api/v1/systems/{system.Id()}");

        var archived = await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/knowledge-entries", NewEntry("Too late"));
        var unknown = await editor.Client.PostAsJsonAsync($"/api/v1/records/{Guid.NewGuid()}/knowledge-entries", NewEntry("Nowhere"));

        Assert.Equal("This record is archived. Restore it before changing its knowledge entries.", await archived.ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal("This system or component does not exist.", await unknown.ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Listing_the_entries_of_an_unknown_record_is_404()
    {
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var response = await reader.Client.GetAsync($"/api/v1/records/{Guid.NewGuid()}/knowledge-entries");

        Assert.Equal("This system or component does not exist.", await response.ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task An_archived_record_takes_no_entry_saves_or_deletes()
    {
        var (editor, system) = await SystemAsync();
        var entry = await CreateAsync(editor, system.Id(), "Filed before archiving");
        await editor.Client.DeleteAsync($"/api/v1/systems/{system.Id()}");

        var saved = await editor.Client.PutAsJsonAsync($"/api/v1/knowledge-entries/{entry.Id()}", UpdateOf(entry));
        var deleted = await editor.Client.DeleteAsync($"/api/v1/knowledge-entries/{entry.Id()}");

        var savedProblem = await saved.ProblemAsync(HttpStatusCode.Conflict);
        var deletedProblem = await deleted.ProblemAsync(HttpStatusCode.Conflict);
        const string title = "This record is archived. Restore it before changing its knowledge entries.";
        Assert.Equal(title, savedProblem["title"]!.GetValue<string>());
        Assert.Equal(title, deletedProblem["title"]!.GetValue<string>());
        Assert.False(savedProblem.ContainsKey("currentConcurrencyStamp"));
        Assert.False(deletedProblem.ContainsKey("currentConcurrencyStamp"));
        Assert.Equal(HttpStatusCode.OK, (await editor.Client.GetAsync($"/api/v1/knowledge-entries/{entry.Id()}")).StatusCode);
    }

    [Fact]
    public async Task A_rich_text_error_comes_back_at_the_member_that_has_it()
    {
        var (editor, system) = await SystemAsync();
        var entry = await CreateAsync(editor, system.Id(), "Too much to say");
        var tooLong = $"<p>{new string('a', 200_001)}</p>";
        var update = UpdateOf(entry);
        update["symptoms"] = tooLong;

        var created = await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/knowledge-entries", new { title = "Long", symptoms = tooLong, solution = "<p>Short.</p>" })).ErrorsAsync();
        var saved = await (await editor.Client.PutAsJsonAsync($"/api/v1/knowledge-entries/{entry.Id()}", update)).ErrorsAsync();

        Assert.Equal(["symptoms"], created.Keys);
        Assert.Equal(["symptoms"], saved.Keys);
        Assert.Equal(["This text is too long."], saved["symptoms"]);
    }

    [Fact]
    public async Task Readers_read_entries_but_cannot_change_them()
    {
        var (editor, system) = await SystemAsync();
        var entry = await CreateAsync(editor, system.Id(), "Read only");
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        Assert.Equal(HttpStatusCode.OK, (await reader.Client.GetAsync($"/api/v1/knowledge-entries/{entry.Id()}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/knowledge-entries", NewEntry("No"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.PutAsJsonAsync($"/api/v1/knowledge-entries/{entry.Id()}", UpdateOf(entry))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.DeleteAsync($"/api/v1/knowledge-entries/{entry.Id()}")).StatusCode);
    }

    [Fact]
    public async Task Adding_an_entry_needs_the_antiforgery_token()
    {
        var (editor, system) = await SystemAsync();
        editor.SendXsrfHeader = false;

        var response = await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/knowledge-entries", NewEntry("No token"));

        Assert.Equal(AntiforgeryMiddleware.Title, await response.ProblemTitleAsync(HttpStatusCode.BadRequest));
    }

    private static object NewEntry(string title) => new
    {
        title,
        symptoms = "<p>The export file is missing.</p>",
        solution = "<p>Restart the export.</p><script>alert(1)</script>",
        tags = new[] { "payroll", "sftp", "PAYROLL" },
    };

    /// <summary>What the entry editor sends back: every member as read, with the stamp it read.</summary>
    private static JsonObject UpdateOf(JsonObject entry)
    {
        var update = new JsonObject();
        foreach (var member in new[] { "title", "symptoms", "cause", "solution", "tags", "concurrencyStamp" })
        {
            update[member] = entry[member]?.DeepClone();
        }

        return update;
    }

    private static async Task<JsonObject> CreateAsync(ApiSession editor, Guid recordId, string title)
    {
        var response = await editor.Client.PostAsJsonAsync($"/api/v1/records/{recordId}/knowledge-entries", NewEntry(title));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.JsonAsync();
    }

    private async Task<(ApiSession Editor, JsonObject System)> SystemAsync()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        return (editor, await editor.CreateSystemAsync(templates.System));
    }
}
