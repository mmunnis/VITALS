using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

/// <summary>
/// A system's or component's history (the audit history spec, 3.1 and 3.5; choices 2 and 4): the record and everything
/// under it, grouped by save, with a kind for each, counts by kind, the people in it, and filters by kind, person and
/// dates; readable by everyone who can read the record.
/// </summary>
public class RecordHistoryTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private static async Task<JsonObject> HistoryAsync(ApiSession session, Guid id, string query = "") =>
        (await session.Client.GetFromJsonAsync<JsonObject>($"/api/v1/records/{id}/history?{query}"))!;

    private static List<(string Kind, string Action, string EntityType)> Events(JsonObject history) =>
        [.. history["saves"]!.AsArray().SelectMany(s => s!["events"]!.AsArray()).Select(e => (e!["kind"]!.GetValue<string>(), e["action"]!.GetValue<string>(), e["entityType"]!.GetValue<string>()))];

    private static int Count(JsonObject history, string kind) =>
        history["kinds"]!.AsArray().Single(k => k!["kind"]!.GetValue<string>() == kind)!["saves"]!.GetValue<int>();

    /// <summary>
    /// Harbor HR with a component (archived later) and a knowledge entry on it, a file, a review, a secret set and
    /// revealed, an export, a link to another system and one from a third (removed again).
    /// </summary>
    private async Task<(ApiSession Editor, JsonObject Harbor, JsonObject Feed, JsonObject Erp)> HarborAsync()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var request = RecordApi.NewSystem(templates.System, RecordApi.UniqueName("Harbor HR"));
        request["values"] = new JsonObject { ["apiKey"] = new JsonObject { ["name"] = "svc_harbor_sftp" } };
        request["extraFields"] = new JsonArray(new JsonObject { ["key"] = "apiKey", ["section"] = "vendor", ["label"] = "API key", ["type"] = "secret" });
        var harbor = await (await editor.Client.PostAsJsonAsync("/api/v1/systems", request)).JsonAsync();
        var feed = await (await editor.Client.PostAsJsonAsync($"/api/v1/systems/{harbor.Id()}/components", new { templateId = templates.Component, name = "Payroll export feed" })).JsonAsync();
        var erp = await editor.CreateSystemAsync(templates.System, RecordApi.UniqueName("Riverton ERP"));
        var kiosk = await editor.CreateSystemAsync(templates.System, RecordApi.UniqueName("Timekeeping Kiosk"));

        Assert.Equal(HttpStatusCode.Created, (await editor.Client.PostAsJsonAsync($"/api/v1/records/{feed.Id()}/knowledge-entries", new { title = "Payroll file rejected", solution = "<p>Resend.</p>" })).StatusCode);
        var file = new ByteArrayContent("diagram"u8.ToArray());
        file.Headers.ContentType = MediaTypeHeaderValue.Parse("text/plain");
        Assert.Equal(HttpStatusCode.Created, (await editor.Client.PostAsync($"/api/v1/records/{harbor.Id()}/attachments", new MultipartFormDataContent { { file, "file", "harbor-architecture.txt" } })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await editor.Client.PostAsJsonAsync($"/api/v1/records/{harbor.Id()}/reviews", new { note = "Checked." })).StatusCode);
        var secretUrl = $"/api/v1/records/{harbor.Id()}/secrets/apiKey/{harbor["values"]!["apiKey"]!["id"]!.GetValue<Guid>()}";
        Assert.True((await editor.Client.PutAsJsonAsync(secretUrl, new { value = "Never-Shown-81f2" })).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.OK, (await editor.Client.PostAsync($"{secretUrl}/reveal", content: null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await editor.Client.PostAsJsonAsync($"/api/v1/records/{harbor.Id()}/export", new { format = "md" })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await editor.Client.PostAsJsonAsync($"/api/v1/records/{harbor.Id()}/links", new { toRecordId = erp.Id(), linkTypeCode = "depends-on" })).StatusCode);
        var incoming = await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{kiosk.Id()}/links", new { toRecordId = harbor.Id(), linkTypeCode = "depends-on" })).JsonAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await editor.Client.DeleteAsync($"/api/v1/links/{incoming.Id()}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await editor.Client.DeleteAsync($"/api/v1/components/{feed.Id()}")).StatusCode);
        return (editor, harbor, feed, erp);
    }

    [Fact]
    public async Task A_systems_history_has_everything_under_it_each_save_with_its_kind()
    {
        var (_, harbor, _, _) = await HarborAsync();
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var history = await HistoryAsync(reader, harbor.Id(), "take=100");

        var events = Events(history);
        Assert.Equal(
            [
                ("components", "archive", "Component"), ("links", "delete", "Link"), ("links", "create", "Link"), ("links", "create", "Link"),
                ("exports", "export", "System"), ("secrets", "reveal", "SecretValue"), ("secrets", "create", "SecretValue"),
            ],
            events.Take(7));
        Assert.Contains(("reviews", "review", "Review"), events);
        Assert.Contains(("record", "review", "System"), events);
        Assert.Contains(("attachments", "create", "Attachment"), events);
        Assert.Contains(("knowledge", "create", "KnowledgeEntry"), events);
        Assert.Contains(("components", "create", "Component"), events);
        Assert.Equal(("record", "create", "System"), events[^1]);
        Assert.Equal((harbor.Id(), "system", harbor["name"]!.GetValue<string>()), (history["recordId"]!.GetValue<Guid>(), history["kind"]!.GetValue<string>(), history["name"]!.GetValue<string>()));
        Assert.Equal((1, 1), (history["components"]!.GetValue<int>(), history["archivedComponents"]!.GetValue<int>()));
        Assert.Equal(history["total"]!.GetValue<int>(), history["matching"]!.GetValue<int>());
        Assert.Equal(
            [("record", 2), ("components", 2), ("knowledge", 1), ("attachments", 1), ("links", 3), ("reviews", 1), ("secrets", 2), ("exports", 1)],
            history["kinds"]!.AsArray().Select(k => (k!["kind"]!.GetValue<string>(), k["saves"]!.GetValue<int>())));
        Assert.DoesNotContain("Never-Shown-81f2", history.ToJsonString(), StringComparison.Ordinal);
        var reveal = history["saves"]!.AsArray().SelectMany(s => s!["events"]!.AsArray()).First(e => e!["action"]!.GetValue<string>() == "reveal")!;
        Assert.Equal(("svc_harbor_sftp", "API key"), (reveal["what"]!.GetValue<string>(), reveal["fields"]![0]!["label"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Kind_person_and_date_filters_narrow_it_and_show_more_pages_back()
    {
        var (editor, harbor, _, _) = await HarborAsync();
        var me = (await editor.Client.GetFromJsonAsync<JsonObject>("/api/v1/me"))!;

        var links = await HistoryAsync(editor, harbor.Id(), "kind=links&kind=exports");
        var mine = await HistoryAsync(editor, harbor.Id(), $"userId={me.Id()}&kind=record,components&take=2");
        var older = await HistoryAsync(editor, harbor.Id(), $"userId={me.Id()}&kind=record,components&take=2&before={mine["next"]!.GetValue<DateTime>():O}");
        var future = await HistoryAsync(editor, harbor.Id(), $"from={DateTime.UtcNow.AddDays(1):O}");

        Assert.Equal(["links", "links", "links", "exports"], Events(links).Select(e => e.Kind));
        Assert.Equal(4, links["matching"]!.GetValue<int>());
        Assert.Equal(["components", "record"], Events(mine).Select(e => e.Kind));
        Assert.Equal(4, mine["matching"]!.GetValue<int>());
        Assert.Equal(2, older["saves"]!.AsArray().Count);
        Assert.Empty(future["saves"]!.AsArray());
        Assert.True(future["total"]!.GetValue<int>() > 0);
        var person = Assert.Single(links["people"]!.AsArray())!;
        Assert.Equal((me.Id(), me["displayName"]!.GetValue<string>(), me["userName"]!.GetValue<string>()), (person["userId"]!.GetValue<Guid>(), person["name"]!.GetValue<string>(), person["userName"]!.GetValue<string>()));
    }

    [Fact]
    public async Task A_components_history_is_its_own_and_what_hangs_off_it()
    {
        var (editor, _, feed, _) = await HarborAsync();

        var history = await HistoryAsync(editor, feed.Id());

        Assert.Equal([("record", "archive", "Component"), ("knowledge", "create", "KnowledgeEntry"), ("record", "create", "Component")], Events(history));
        Assert.Equal(("component", 0), (history["kind"]!.GetValue<string>(), history["components"]!.GetValue<int>()));
    }

    [Fact]
    public async Task A_new_record_has_one_save_and_unknown_records_and_bad_filters_are_refused()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var fresh = await editor.CreateSystemAsync(templates.System);

        var history = await HistoryAsync(editor, fresh.Id());
        var missing = await editor.Client.GetAsync($"/api/v1/records/{Guid.NewGuid()}/history");
        var errors = await (await editor.Client.GetAsync($"/api/v1/records/{fresh.Id()}/history?kind=widgets&take=500")).ErrorsAsync();

        Assert.Equal((1, 1), (history["total"]!.GetValue<int>(), history["saves"]!.AsArray().Count));
        Assert.Null(history["next"]);
        Assert.Equal("This system or component does not exist.", await missing.ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal(["kind", "take"], errors.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(HttpStatusCode.Unauthorized, (await new ApiSession(factory).Client.GetAsync($"/api/v1/records/{fresh.Id()}/history")).StatusCode);
    }
}
