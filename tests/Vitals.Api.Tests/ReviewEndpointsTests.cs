using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class ReviewEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task A_review_answers_201_and_leaves_the_records_stamp_alone()
    {
        var (editor, system) = await SystemAsync();

        var response = await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/reviews", new { note = "  Checked contacts and certificates.  " });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"/api/v1/records/{system.Id()}/reviews", response.Headers.Location?.OriginalString);
        var added = await response.JsonAsync();
        Assert.Equal("Checked contacts and certificates.", added["review"]!["note"]!.GetValue<string>());
        Assert.Equal(system.Id(), added["review"]!["recordId"]!.GetValue<Guid>());
        var record = (await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems/{system.Id()}"))!;
        Assert.Equal(system.Stamp(), record.Stamp());
        Assert.Equal(added["lastReviewedAt"]!.GetValue<DateTime>(), record["lastReviewedAt"]!.GetValue<DateTime>());
        Assert.Equal(added["nextReviewDue"]!.GetValue<string>(), record["nextReviewDue"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.OK, (await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", RecordApi.UpdateOf(system))).StatusCode);
    }

    [Fact]
    public async Task Reviews_are_listed_newest_first_and_the_body_is_optional()
    {
        var (editor, system) = await SystemAsync();
        await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/reviews", new { note = "First" });
        Assert.Equal(HttpStatusCode.Created, (await editor.Client.PostAsync($"/api/v1/records/{system.Id()}/reviews", content: null)).StatusCode);
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var reviews = await reader.Client.GetFromJsonAsync<JsonArray>($"/api/v1/records/{system.Id()}/reviews");

        Assert.Equal(2, reviews!.Count);
        Assert.Null(reviews[0]!["note"]);
        Assert.Equal("First", reviews[1]!["note"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_long_note_is_refused_at_note()
    {
        var (editor, system) = await SystemAsync();

        var errors = await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/reviews", new { note = new string('n', 4001) })).ErrorsAsync();

        Assert.Equal(["Use at most 4000 characters."], errors["note"]);
    }

    [Fact]
    public async Task Archived_and_unknown_records_cannot_be_reviewed()
    {
        var (editor, system) = await SystemAsync();
        await editor.Client.DeleteAsync($"/api/v1/systems/{system.Id()}");

        Assert.Equal("This record is archived. Restore it before reviewing it.", await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/reviews", new { })).ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal("This system or component does not exist.", await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{Guid.NewGuid()}/reviews", new { })).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("This system or component does not exist.", await (await editor.Client.GetAsync($"/api/v1/records/{Guid.NewGuid()}/reviews")).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Readers_cannot_review_and_editors_need_the_antiforgery_token()
    {
        var (editor, system) = await SystemAsync();
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);
        editor.SendXsrfHeader = false;

        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/reviews", new { })).StatusCode);
        Assert.Equal(AntiforgeryMiddleware.Title, await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/reviews", new { })).ProblemTitleAsync(HttpStatusCode.BadRequest));
    }

    private async Task<(ApiSession Editor, JsonObject System)> SystemAsync()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        return (editor, await editor.CreateSystemAsync(templates.System));
    }
}
