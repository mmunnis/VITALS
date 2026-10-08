using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Http;
using Vitals.Api.Search;
using Vitals.Api.Tests.Support;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Search;
using Vitals.Search.Index;

namespace Vitals.Api.Tests;

/// <summary>
/// The search endpoints (sub-project 4 spec 4a, 5 and 6): what a hit says, filters and counts, paging, quick results,
/// rebuilding, who may do what, the limits on a query and the rate limit of searches. Each test has a host of its own
/// (its own database and index), so counts are its own.
/// </summary>
public class SearchEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    /// <summary>
    /// A host with Harbor HR (alias HHR, class A, Production, a server with a DNS alias), its payroll export feed and
    /// KB-0001, Riverton ERP (class B), and a runbook.
    /// </summary>
    private static async Task<(WebApplicationFactory<Program> Host, ApiSession Reader, JsonObject Harbor, JsonObject Erp)> EstateAsync(WebApplicationFactory<Program> host)
    {
        var templates = await host.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);
        var harbor = RecordApi.NewSystem(templates.System, "Harbor HR");
        harbor["aliases"] = new JsonArray("HHR");
        harbor["shortDescription"] = "Payroll and HR for county staff";
        harbor["ownerName"] = "Dana Whitfield";
        harbor["values"] = JsonNode.Parse("""{ "environments": [ { "host": "hrapp01.riverton.example", "aliases": ["hrsql-p02.riverton.example"], "ips": ["10.20.30.41"], "environment": "Production" } ] }""");
        var created = await editor.Client.PostAsJsonAsync("/api/v1/systems", harbor);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var system = await created.JsonAsync();
        var erp = RecordApi.NewSystem(templates.System, "Riverton ERP");
        erp["classCode"] = "B";
        erp["shortDescription"] = "Payroll totals and the general ledger";
        var erpSystem = await (await editor.Client.PostAsJsonAsync("/api/v1/systems", erp)).JsonAsync();
        var feed = await (await editor.Client.PostAsJsonAsync($"/api/v1/systems/{system.Id()}/components", new JsonObject { ["name"] = "Payroll export feed", ["templateId"] = templates.Component })).JsonAsync();
        Assert.True((await editor.Client.PostAsJsonAsync($"/api/v1/records/{feed.Id()}/knowledge-entries", new { title = "Payroll export fails with SFTP timeout", solution = "<p>Restore the <strong>RIV-HR-SFTP</strong> rule.</p>" })).IsSuccessStatusCode);
        var file = new ByteArrayContent("Escalate the SFTP timeout to Northwind Bank."u8.ToArray());
        file.Headers.ContentType = MediaTypeHeaderValue.Parse("text/plain");
        using var form = new MultipartFormDataContent { { file, "file", "runbook.txt" } };
        Assert.Equal(HttpStatusCode.Created, (await editor.Client.PostAsync($"/api/v1/records/{system.Id()}/attachments", form)).StatusCode);
        await host.Services.GetRequiredService<SearchIndexer>().RunOnceAsync();
        return (host, await ApiSession.WithRoleAsync(host, Roles.Reader), system, erpSystem);
    }

    [Fact]
    public async Task A_reader_searches_and_each_hit_says_what_and_where_it_is_and_why_it_ranked()
    {
        await using var host = factory.With();
        var (_, reader, harbor, _) = await EstateAsync(host);

        var response = await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=hhr");

        var hit = response!["hits"]![0]!;
        Assert.Equal(("system", "Harbor HR", "Alias", "<mark>HHR</mark>"), (hit["kind"]!.GetValue<string>(), hit["title"]!.GetValue<string>(), hit["reason"]!.GetValue<string>(), hit["snippet"]!.GetValue<string>()));
        Assert.Equal(
            (harbor.Id(), "system", harbor.Id(), "A", false),
            (hit["record"]!.Id(), hit["record"]!["kind"]!.GetValue<string>(), hit["record"]!["systemId"]!.GetValue<Guid>(), hit["record"]!["classCode"]!.GetValue<string>(), hit["record"]!["isArchived"]!.GetValue<bool>()));
        Assert.Equal((1, 25, false, 0), (response["page"]!.GetValue<int>(), response["pageSize"]!.GetValue<int>(), response["rebuilding"]!.GetValue<bool>(), response["ignoredWords"]!.GetValue<int>()));
    }

    [Fact]
    public async Task Knowledge_entries_hosts_and_attachments_say_where_they_matched()
    {
        await using var host = factory.With();
        var (_, reader, _, _) = await EstateAsync(host);

        var entry = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=KB-0001"))!["hits"]![0]!;
        var server = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=10.20.30.41"))!["hits"]![0]!;
        var page = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=northwind"))!["hits"]![0]!;

        Assert.Equal(("knowledgeEntry", "KB number", "KB-0001", "Payroll export feed"), (entry["kind"]!.GetValue<string>(), entry["reason"]!.GetValue<string>(), entry["knowledge"]!["displayNumber"]!.GetValue<string>(), entry["record"]!["name"]!.GetValue<string>()));
        Assert.Equal(("field", "IP address", "environments", "server", true), (server["kind"]!.GetValue<string>(), server["reason"]!.GetValue<string>(), server["field"]!["key"]!.GetValue<string>(), server["field"]!["type"]!.GetValue<string>(), server["exact"]!.GetValue<bool>()));
        Assert.Equal(("attachment", "In runbook.txt", "runbook.txt", 1), (page["kind"]!.GetValue<string>(), page["reason"]!.GetValue<string>(), page["attachment"]!["fileName"]!.GetValue<string>(), page["attachment"]!["page"]!.GetValue<int>()));
    }

    [Fact]
    public async Task Filters_narrow_the_hits_and_counts_say_what_each_value_holds()
    {
        await using var host = factory.With();
        var (_, reader, _, erp) = await EstateAsync(host);

        var response = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=payroll&class=B&kind=system&kind=field"))!;

        Assert.Equal([erp.Id()], response["hits"]!.AsArray().Select(h => h!["record"]!.Id()));
        var counts = response["counts"]!;
        Assert.Equal(
            [("A", "A", 1), ("B", "B", 1), ("C", "C", 0), ("D", "D", 0)],
            counts["class"]!.AsArray().Select(c => (c!["value"]!.GetValue<string>(), c["label"]!.GetValue<string>(), c["count"]!.GetValue<int>())));
        Assert.Equal(
            [("system", "System", 1), ("component", "Component", 0), ("field", "Field", 0), ("knowledgeEntry", "Knowledge entry", 0), ("attachment", "Attachment", 0)],
            counts["kind"]!.AsArray().Select(c => (c!["value"]!.GetValue<string>(), c["label"]!.GetValue<string>(), c["count"]!.GetValue<int>())));
        Assert.Equal(["Development", "Production"], counts["environment"]!.AsArray().Select(c => c!["value"]!.GetValue<string>()));
        Assert.Equal([("active", 1), ("archived", 0)], counts["archived"]!.AsArray().Select(c => (c!["value"]!.GetValue<string>(), c["count"]!.GetValue<int>())));
        Assert.Contains(counts["template"]!.AsArray(), c => c!["label"]!.GetValue<string>() == "Vended System");
    }

    [Fact]
    public async Task Archived_records_are_found_only_when_asked_for()
    {
        await using var host = factory.With();
        var (_, reader, _, erp) = await EstateAsync(host);
        var admin = await ApiSession.AdminAsync(host);
        Assert.True((await admin.Client.DeleteAsync($"/api/v1/systems/{erp.Id()}")).IsSuccessStatusCode);
        await host.Services.GetRequiredService<SearchIndexer>().RunOnceAsync();

        var active = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=ledger"))!;
        var all = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=ledger&archived=true"))!;

        Assert.Empty(active["hits"]!.AsArray());
        Assert.Equal(1, active["counts"]!["archived"]![1]!["count"]!.GetValue<int>());
        Assert.True(Assert.Single(all["hits"]!.AsArray())!["record"]!["isArchived"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Results_come_a_page_at_a_time()
    {
        await using var host = factory.With();
        var (_, reader, _, _) = await EstateAsync(host);

        var all = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=payroll&pageSize=100"))!;
        var second = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=payroll&page=2&pageSize=1"))!;

        Assert.True(all["total"]!.GetValue<int>() >= 3);
        Assert.Equal(all["hits"]![1]!["id"]!.GetValue<string>(), Assert.Single(second["hits"]!.AsArray())!["id"]!.GetValue<string>());
        Assert.Equal(all["total"]!.GetValue<int>(), second["total"]!.GetValue<int>());
    }

    [Theory]
    [InlineData("q", "?q={long}", "Use at most 200 characters.")]
    [InlineData("pageSize", "?q=harbor&pageSize=101", "Use a page size from 1 to 100.")]
    [InlineData("page", "?q=harbor&page=0", "Use a page number of 1 or more.")]
    [InlineData("page", "?q=harbor&page=41", "Only the first 1,000 results can be paged through. Narrow the search.")]
    [InlineData("kind", "?q=harbor&kind=secret", "Use system, component, field, knowledgeEntry or attachment.")]
    [InlineData("template", "?q=harbor&template=vended", "Use the ids of templates.")]
    [InlineData("sort", "?q=harbor&sort=oldest", "Use best, newest or system.")]
    public async Task A_search_out_of_bounds_is_a_validation_problem(string path, string query, string message)
    {
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var errors = await (await reader.Client.GetAsync("/api/v1/search" + query.Replace("{long}", new string('a', 201), StringComparison.Ordinal))).ErrorsAsync();

        Assert.Equal([message], errors[path]);
    }

    [Fact]
    public async Task Quick_results_give_a_few_of_each_group()
    {
        await using var host = factory.With();
        var (_, reader, harbor, _) = await EstateAsync(host);

        var quick = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search/quick?q=hrapp"))!;
        var words = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search/quick?q=payroll"))!;

        var found = Assert.Single(quick["hosts"]!.AsArray())!;
        Assert.Equal(("hrapp01.riverton.example", harbor.Id(), "<mark>hrapp</mark>01.riverton.example"), (found["host"]!.GetValue<string>(), found["hit"]!["record"]!.Id(), found["hit"]!["snippet"]!.GetValue<string>()));
        var records = words["records"]!.AsArray().Select(h => h!["title"]!.GetValue<string>()).ToList();
        Assert.Equal("Payroll export feed", records[0]);
        Assert.Equal(["Harbor HR", "Riverton ERP"], records.Skip(1).Order());
        Assert.Single(words["knowledge"]!.AsArray());
        Assert.False(words["rebuilding"]!.GetValue<bool>());
        Assert.Equal(["q"], (await (await reader.Client.GetAsync($"/api/v1/search/quick?q={new string('a', 201)}")).ErrorsAsync()).Keys);
    }

    [Fact]
    public async Task A_hit_says_where_its_record_sits_and_quick_results_count_their_groups()
    {
        await using var host = factory.With();
        var (_, reader, _, _) = await EstateAsync(host);

        var systemHit = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=hhr"))!["hits"]![0]!;
        var system = systemHit["record"]!;
        var entry = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=kb1"))!["hits"]![0]!;
        var field = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=hrapp01"))!["hits"]![0]!;
        var component = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=export&kind=component"))!["hits"]![0]!["record"]!;
        var search = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=payroll"))!;
        var quick = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search/quick?q=payroll"))!;

        Assert.Equal(("Vended", "Dana Whitfield", "Vended System"), (system["type"]!.GetValue<string>(), system["owner"]!.GetValue<string>(), system["template"]!.GetValue<string>()));
        Assert.Equal(("Vended", null, "Interface"), (component["type"]!.GetValue<string>(), component["owner"]?.GetValue<string>(), component["template"]!.GetValue<string>()));
        Assert.Equal(component["templateId"]!.GetValue<Guid>(), (await host.ReferenceDataAsync()).Component);
        Assert.Equal(
            ("Payroll and HR for county staff", "Restore the RIV-HR-SFTP rule.", null),
            (systemHit["context"]!.GetValue<string>(), entry["context"]!.GetValue<string>(), field["context"]?.GetValue<string>()));
        Assert.Equal(search["total"]!.GetValue<int>(), quick["total"]!.GetValue<int>());
        Assert.Equal((3, 1, 0), (quick["recordsTotal"]!.GetValue<int>(), quick["knowledgeTotal"]!.GetValue<int>(), quick["attachmentsTotal"]!.GetValue<int>()));
    }

    [Fact]
    public async Task A_hosts_first_label_finds_it_exactly_first()
    {
        await using var host = factory.With();
        var (_, reader, harbor, _) = await EstateAsync(host);

        var hit = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=HRAPP01"))!["hits"]![0]!;
        var found = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search/quick?q=hrapp01"))!["hosts"]![0]!;

        Assert.Equal(("field", "Host name", true, 4), (hit["kind"]!.GetValue<string>(), hit["reason"]!.GetValue<string>(), hit["exact"]!.GetValue<bool>(), hit["strength"]!.GetValue<int>()));
        Assert.Equal(
            ("hrapp01.riverton.example", harbor.Id(), true, "<mark>hrapp01</mark>.riverton.example"),
            (found["host"]!.GetValue<string>(), found["hit"]!["record"]!.Id(), found["hit"]!["exact"]!.GetValue<bool>(), found["hit"]!["snippet"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Results_come_best_first_newest_first_or_by_system_and_say_how_long_they_took()
    {
        await using var host = factory.With();
        var (_, reader, _, _) = await EstateAsync(host);

        async Task<JsonObject> Search(string sort) => (await reader.Client.GetFromJsonAsync<JsonObject>($"/api/v1/search?q=payroll{sort}&pageSize=100"))!;
        var best = await Search(string.Empty);
        var newest = (await Search("&sort=newest"))["hits"]!.AsArray();
        var bySystem = (await Search("&sort=SYSTEM"))["hits"]!.AsArray();
        var quick = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search/quick?q=payroll"))!;

        Assert.Equal(Ids(best["hits"]!.AsArray()), Ids((await Search("&sort=best"))["hits"]!.AsArray()));
        Assert.Equal(Ids(best["hits"]!.AsArray()).Order(), Ids(newest).Order());
        var dates = newest.Select(h => h!["date"]!.GetValue<DateTime>()).ToList();
        Assert.Equal(dates.OrderDescending(), dates);
        Assert.All(dates, d => Assert.Equal(DateTimeKind.Utc, d.Kind));
        var systems = bySystem.Select(h => h!["record"]!["systemName"]!.GetValue<string>()).ToList();
        Assert.Equal(systems.Order(StringComparer.OrdinalIgnoreCase), systems);
        Assert.True(best["tookMs"]!.GetValue<int>() >= 0 && quick["tookMs"]!.GetValue<int>() >= 0);

        static IEnumerable<string> Ids(JsonArray hits) => hits.Select(h => h!["id"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_hit_says_how_many_terms_it_matched_its_date_and_a_files_size()
    {
        await using var host = factory.With();
        var (_, reader, _, _) = await EstateAsync(host);

        var hits = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=payroll%20timeout&pageSize=100"))!["hits"]!.AsArray();
        var file = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=runbook.txt"))!["hits"]![0]!;

        (int, int) Terms(string title) => hits.Where(h => h!["title"]!.GetValue<string>() == title).Select(h => (h!["termsMatched"]!.GetValue<int>(), h["termsTotal"]!.GetValue<int>())).First();
        Assert.Equal((2, 2), Terms("Payroll export fails with SFTP timeout"));
        Assert.Equal((1, 2), Terms("Riverton ERP"));
        Assert.Equal(("File name", "Escalate the SFTP timeout to Northwind Bank."u8.Length), (file["reason"]!.GetValue<string>(), file["attachment"]!["sizeBytes"]!.GetValue<int>()));
        Assert.InRange(file["date"]!.GetValue<DateTime>(), DateTime.UtcNow.AddHours(-1), DateTime.UtcNow.AddMinutes(1));
    }

    [Fact]
    public async Task A_hit_on_a_host_says_its_environment_its_address_and_what_an_alias_points_at()
    {
        await using var host = factory.With();
        var (_, reader, _, _) = await EstateAsync(host);

        async Task<JsonNode> First(string q) => (await reader.Client.GetFromJsonAsync<JsonObject>($"/api/v1/search?q={q}"))!["hits"]![0]!;
        (string?, string?, string?, string?) Host(JsonNode hit) => (hit["host"]!["name"]!.GetValue<string>(), hit["host"]!["environment"]?.GetValue<string>(), hit["host"]!["address"]?.GetValue<string>(), hit["host"]!["aliasOf"]?.GetValue<string>());
        var quick = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search/quick?q=hrsql"))!["hosts"]![0]!;

        Assert.Equal(("hrapp01.riverton.example", "Production", "10.20.30.41", null), Host(await First("hrapp01")));
        Assert.Equal(("hrsql-p02.riverton.example", "Production", "10.20.30.41", "hrapp01.riverton.example"), Host(await First("hrsql-p02")));
        Assert.Equal(("hrapp01.riverton.example", "Production", "10.20.30.41", null), Host(await First("10.20.30.41")));
        Assert.Equal(("hrsql-p02.riverton.example", "hrapp01.riverton.example"), (quick["host"]!.GetValue<string>(), quick["hit"]!["host"]!["aliasOf"]!.GetValue<string>()));
        Assert.Null((await First("KB-0001"))["host"]);
    }

    [Theory]
    [InlineData("  Payroll   and HR\n for staff ", "Payroll and HR for staff")]
    [InlineData(" ", null)]
    [InlineData(null, null)]
    public void A_context_is_one_line(string? text, string? context) =>
        Assert.Equal(context, Vitals.Api.Contracts.SearchHitResponse.Shorten(text));

    [Fact]
    public void A_long_context_is_cut_at_a_word()
    {
        var context = Vitals.Api.Contracts.SearchHitResponse.Shorten(string.Join(' ', Enumerable.Repeat("payroll", 40)))!;

        Assert.EndsWith("payroll…", context, StringComparison.Ordinal);
        Assert.True(context.Length <= Vitals.Api.Contracts.SearchHitResponse.ContextLength);
        Assert.Equal(new string('a', 178) + "…", Vitals.Api.Contracts.SearchHitResponse.Shorten(new string('a', 178) + "😀😀"));
    }

    [Fact]
    public async Task While_the_index_is_rebuilt_searches_say_so()
    {
        await using var host = factory.With();
        var (_, reader, _, _) = await EstateAsync(host);
        host.Services.GetRequiredService<ISearchIndex>().Rebuilding = true;

        Assert.True((await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=harbor"))!["rebuilding"]!.GetValue<bool>());
        Assert.True((await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search/quick?q=harbor"))!["rebuilding"]!.GetValue<bool>());
    }

    [Fact]
    public async Task An_administrator_asks_every_server_to_rebuild_and_it_is_audited()
    {
        await using var host = factory.With();
        var (_, reader, _, _) = await EstateAsync(host);
        var admin = await ApiSession.AdminAsync(host);
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);

        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.PostAsync("/api/v1/search/rebuild", null)).StatusCode);
        var response = await admin.Client.PostAsync("/api/v1/search/rebuild", null);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(1, (await response.JsonAsync())["generation"]!.GetValue<long>());
        await host.Services.GetRequiredService<SearchIndexer>().RunOnceAsync();
        Assert.Equal(1, host.Services.GetRequiredService<ISearchIndex>().State!.Generation);
        Assert.Equal("Harbor HR", (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search?q=harbor"))!["hits"]![0]!["title"]!.GetValue<string>());
        using var scope = host.Services.CreateScope();
        Assert.True(await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().AuditEvents.AnyAsync(e => e.EntityType == AuditEntityTypes.Setting && e.EntityId == SearchFeed.GenerationKey));
    }

    [Fact]
    public async Task Searches_have_a_rate_limit_of_their_own()
    {
        await using var host = factory.With(("Api:Limits:SearchRequestsPerWindow", "2"), ("Api:Limits:UnsafeRequestsPerWindow", "2"));
        var reader = await ApiSession.WithRoleAsync(host, Roles.Reader);

        Assert.Equal(HttpStatusCode.OK, (await reader.Client.GetAsync("/api/v1/search?q=harbor")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await reader.Client.GetAsync("/api/v1/search/quick?q=harbor")).StatusCode);
        var refused = await reader.Client.GetAsync("/api/v1/search?q=harbor");

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Equal(RequestLimits.TooManySearchesTitle, (await refused.JsonAsync())["title"]!.GetValue<string>());
        Assert.NotNull(refused.Headers.RetryAfter);

        // Changes are counted apart: the reader's searches used up don't stop a change.
        Assert.True((await reader.Client.PutAsJsonAsync("/api/v1/me/preferences", new { theme = "dark" })).IsSuccessStatusCode);
    }
}
