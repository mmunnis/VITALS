using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class LinkEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task A_link_shows_on_both_records_with_their_labels()
    {
        var (editor, from, to) = await TwoSystemsAsync();

        var response = await editor.Client.PostAsJsonAsync($"/api/v1/records/{from.Id()}/links", new { toRecordId = to.Id(), linkTypeCode = "Depends-On", note = "Nightly feed" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"/api/v1/records/{from.Id()}/links", response.Headers.Location?.OriginalString);
        var link = await response.JsonAsync();
        Assert.Equal("outgoing", link["direction"]!.GetValue<string>());
        Assert.Equal("depends-on", link["linkTypeCode"]!.GetValue<string>());
        Assert.Equal("Depends on", link["label"]!.GetValue<string>());
        Assert.Equal(to["name"]!.GetValue<string>(), link["otherRecordName"]!.GetValue<string>());
        var incoming = Assert.Single((await editor.Client.GetFromJsonAsync<JsonArray>($"/api/v1/records/{to.Id()}/links"))!)!;
        Assert.Equal("incoming", incoming["direction"]!.GetValue<string>());
        Assert.Equal("Required by", incoming["label"]!.GetValue<string>());
        Assert.Equal(from.Id(), incoming["otherRecordId"]!.GetValue<Guid>());
    }

    [Fact]
    public async Task A_system_lists_its_components_links_with_include_components()
    {
        var templates = await factory.ReferenceDataAsync();
        var (editor, cluster, harbor) = await TwoSystemsAsync();
        var payroll = await (await editor.Client.PostAsJsonAsync($"/api/v1/systems/{cluster.Id()}/components", new { templateId = templates.Component, name = "Payroll database" })).JsonAsync();
        await editor.Client.PostAsJsonAsync($"/api/v1/records/{harbor.Id()}/links", new { toRecordId = payroll.Id(), linkTypeCode = "depends-on" });

        var own = await (await editor.Client.GetAsync($"/api/v1/records/{cluster.Id()}/links")).JsonArrayAsync();
        var all = await (await editor.Client.GetAsync($"/api/v1/records/{cluster.Id()}/links?includeComponents=true")).JsonArrayAsync();
        var fromHarbor = Assert.Single(await (await editor.Client.GetAsync($"/api/v1/records/{harbor.Id()}/links")).JsonArrayAsync())!;

        Assert.Empty(own);
        var link = Assert.Single(all)!;
        Assert.Equal((payroll.Id(), "Required by", harbor.Id(), "A"), (link["recordId"]!.GetValue<Guid>(), link["label"]!.GetValue<string>(), link["otherRecordId"]!.GetValue<Guid>(), link["otherRecordClassCode"]!.GetValue<string>()));
        Assert.Equal(
            (cluster.Id(), cluster["name"]!.GetValue<string>(), templates.Component),
            (fromHarbor["otherRecordSystemId"]!.GetValue<Guid>(), fromHarbor["otherRecordSystemName"]!.GetValue<string>(), fromHarbor["otherRecordTemplateId"]!.GetValue<Guid>()));
    }

    [Fact]
    public async Task Validation_errors_come_back_at_the_documented_paths()
    {
        var (editor, from, _) = await TwoSystemsAsync();

        var errors = await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{from.Id()}/links", new { toRecordId = from.Id(), linkTypeCode = "owned-by", note = new string('n', 4001) })).ErrorsAsync();

        Assert.Equal(["A record can't link to itself."], errors["toRecordId"]);
        Assert.Equal(["owned-by is not a link type."], errors["linkTypeCode"]);
        Assert.Equal(["Use at most 4000 characters."], errors["note"]);
    }

    [Fact]
    public async Task The_same_link_twice_is_a_conflict()
    {
        var (editor, from, to) = await TwoSystemsAsync();
        await editor.Client.PostAsJsonAsync($"/api/v1/records/{from.Id()}/links", new { toRecordId = to.Id(), linkTypeCode = "replaced-by" });

        var response = await editor.Client.PostAsJsonAsync($"/api/v1/records/{from.Id()}/links", new { toRecordId = to.Id(), linkTypeCode = "replaced-by" });

        Assert.Equal($"{from["name"]} is already linked to {to["name"]} as \"Replaced by\".", await response.ProblemTitleAsync(HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Links_between_two_archived_records_are_frozen()
    {
        var (editor, from, to) = await TwoSystemsAsync();
        var link = await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{from.Id()}/links", new { toRecordId = to.Id(), linkTypeCode = "depends-on" })).JsonAsync();
        await editor.Client.DeleteAsync($"/api/v1/systems/{from.Id()}");
        await editor.Client.DeleteAsync($"/api/v1/systems/{to.Id()}");
        const string frozen = "Both records are archived. Restore one of them before changing their links.";

        Assert.Equal(frozen, await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{from.Id()}/links", new { toRecordId = to.Id(), linkTypeCode = "replaced-by" })).ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal(frozen, await (await editor.Client.DeleteAsync($"/api/v1/links/{link.Id()}")).ProblemTitleAsync(HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Deleting_a_link_answers_204_and_removes_it_from_both_records()
    {
        var (editor, from, to) = await TwoSystemsAsync();
        var link = await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{from.Id()}/links", new { toRecordId = to.Id(), linkTypeCode = "depends-on" })).JsonAsync();

        var deleted = await editor.Client.DeleteAsync($"/api/v1/links/{link.Id()}");

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Empty((await editor.Client.GetFromJsonAsync<JsonArray>($"/api/v1/records/{from.Id()}/links"))!);
        Assert.Empty((await editor.Client.GetFromJsonAsync<JsonArray>($"/api/v1/records/{to.Id()}/links"))!);
        Assert.Equal("This link does not exist.", await (await editor.Client.DeleteAsync($"/api/v1/links/{link.Id()}")).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Links_of_an_unknown_record_are_404()
    {
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);

        const string missing = "This system or component does not exist.";

        Assert.Equal(missing, await (await editor.Client.GetAsync($"/api/v1/records/{Guid.NewGuid()}/links")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal(missing, await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{Guid.NewGuid()}/links", new { toRecordId = Guid.NewGuid(), linkTypeCode = "depends-on" })).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Readers_cannot_change_links_and_editors_need_the_antiforgery_token()
    {
        var (editor, from, to) = await TwoSystemsAsync();
        var link = await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{from.Id()}/links", new { toRecordId = to.Id(), linkTypeCode = "depends-on" })).JsonAsync();
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);
        editor.SendXsrfHeader = false;

        Assert.Equal(HttpStatusCode.OK, (await reader.Client.GetAsync($"/api/v1/records/{from.Id()}/links")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.PostAsJsonAsync($"/api/v1/records/{from.Id()}/links", new { toRecordId = to.Id(), linkTypeCode = "replaced-by" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.Client.DeleteAsync($"/api/v1/links/{link.Id()}")).StatusCode);
        Assert.Equal(AntiforgeryMiddleware.Title, await (await editor.Client.DeleteAsync($"/api/v1/links/{link.Id()}")).ProblemTitleAsync(HttpStatusCode.BadRequest));
    }

    private async Task<(ApiSession Editor, JsonObject From, JsonObject To)> TwoSystemsAsync()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        return (editor, await editor.CreateSystemAsync(templates.System), await editor.CreateSystemAsync(templates.System));
    }
}
