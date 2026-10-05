using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Http;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class SystemEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task Creating_a_system_answers_201_with_the_read_model()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var body = RecordApi.NewSystem(templates.System, RecordApi.UniqueName("Harbor HR"));
        body["values"] = new JsonObject { ["renewalDate"] = "2027-01-31", ["serviceNowCi"] = new JsonObject { ["externalId"] = "CI0004127" } };

        var response = await editor.Client.PostAsJsonAsync("/api/v1/systems", body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var system = await response.JsonAsync();
        Assert.Equal($"/api/v1/systems/{system.Id()}", response.Headers.Location?.OriginalString);
        Assert.Equal("system", system["kind"]!.GetValue<string>());
        Assert.Equal("Vended System", system["templateName"]!.GetValue<string>());
        Assert.Equal(["overview", "environments", "supportContacts", "vendor"], system["layout"]!.AsArray().Select(s => s!["key"]!.GetValue<string>()));
        Assert.All(system["layout"]!.AsArray(), s => Assert.Equal("template", s!["source"]!.GetValue<string>()));
        Assert.Equal("CI0004127", system["values"]!["serviceNowCi"]!["externalId"]!.GetValue<string>());
        Assert.Equal("ServiceNow CI", system["values"]!["serviceNowCi"]!["source"]!.GetValue<string>());
        Assert.Equal(["serviceNowCi"], system["pinnedFields"]!.AsArray().Select(k => k!.GetValue<string>()));
        Assert.Equal(["vendorName"], system["missingRequired"]!.AsArray().Select(k => k!.GetValue<string>()));
        Assert.Equal("date", system["expiring"]![0]!["kind"]!.GetValue<string>());
        Assert.Equal("2027-01-31", system["expiring"]![0]!["expiresOn"]!.GetValue<string>());
        Assert.Empty(system["extraFields"]!.AsArray());
        Assert.Empty(system["components"]!.AsArray());
        Assert.Equal(0, system["knowledgeEntryCount"]!.GetValue<int>());
        Assert.NotEqual(Guid.Empty, system.Stamp());
    }

    [Fact]
    public async Task Readers_read_a_system_back_by_id()
    {
        var templates = await factory.ReferenceDataAsync();
        var created = await (await ApiSession.WithRoleAsync(factory, Roles.Editor)).CreateSystemAsync(templates.System);
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var read = await reader.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems/{created.Id()}");

        Assert.Equal(created.ToJsonString(), read!.ToJsonString());
    }

    [Fact]
    public async Task Validation_errors_come_back_at_the_documented_paths()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var serverId = Guid.NewGuid();
        var body = new JsonObject
        {
            ["name"] = " ",
            ["templateId"] = templates.System,
            ["classCode"] = "A",
            ["ownerEmail"] = "not an email",
            ["values"] = new JsonObject
            {
                ["renewalDate"] = "31/01/2027",
                ["environments"] = new JsonArray(new JsonObject { ["id"] = serverId, ["host"] = "hrapp-p01", ["ips"] = new JsonArray("10.20.4.11", "10.20.4") }),
                ["unknownField"] = "x",
            },
            ["extraFields"] = new JsonArray(new JsonObject { ["key"] = "Bad Key", ["section"] = "overview", ["label"] = "Bad", ["type"] = "text" }),
        };

        var errors = await (await editor.Client.PostAsJsonAsync("/api/v1/systems", body)).ErrorsAsync();

        Assert.Equal(["Enter a name."], errors["name"]);
        Assert.Equal(["Choose a system type."], errors["typeCode"]);
        Assert.Equal(["Enter a valid email address."], errors["ownerEmail"]);
        Assert.True(errors.ContainsKey("values.renewalDate"));
        Assert.True(errors.ContainsKey($"values.environments[{serverId}].ips[1]"));
        Assert.Equal(["This field is not part of the template or the record's added fields."], errors["values.unknownField"]);
        Assert.True(errors.ContainsKey("extraFields[0].key"));
    }

    [Fact]
    public async Task A_key_repeated_in_values_or_settings_is_refused_at_its_part()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var body = $$"""
            {
              "name": "{{RecordApi.UniqueName("Repeated")}}", "typeCode": "Vended", "classCode": "A", "templateId": "{{templates.System}}",
              "values": { "vendorName": "Northwind", "vendorName": "Contoso" },
              "extraFields": [ { "key": "notes", "section": "overview", "label": "Notes", "type": "text", "settings": { "maxLength": 10, "maxLength": 20 } } ]
            }
            """;

        var errors = await (await editor.Client.PostAsync("/api/v1/systems", RecordApi.RawJson(body))).ErrorsAsync();

        Assert.Equal(["values", "extraFields[0].settings"], errors.Keys);
        Assert.Equal([RequestJson.RepeatedKeyMessage], errors["values"]);
    }

    [Fact]
    public async Task A_component_template_is_refused_at_template_id()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);

        var errors = await (await editor.Client.PostAsJsonAsync("/api/v1/systems", RecordApi.NewSystem(templates.Component))).ErrorsAsync();

        Assert.Equal(["This template is for components. Choose a system template."], errors["templateId"]);
    }

    [Fact]
    public async Task A_request_without_a_template_is_a_bad_request()
    {
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);

        var response = await editor.Client.PostAsJsonAsync("/api/v1/systems", new { name = "No Template", typeCode = "Vended", classCode = "A" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_duplicate_name_is_a_conflict()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var name = RecordApi.UniqueName("Permit Portal");
        await editor.CreateSystemAsync(templates.System, name);

        var response = await editor.Client.PostAsJsonAsync("/api/v1/systems", RecordApi.NewSystem(templates.System, name.ToUpperInvariant()));

        Assert.Equal($"A system named {name} already exists.", await response.ProblemTitleAsync(HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task The_list_is_filtered_sorted_and_paged()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var owner = RecordApi.UniqueName("Owner");
        foreach (var (name, classCode) in new[] { ("Charlie", "A"), ("alpha", "B"), ("Bravo", "B") })
        {
            var body = RecordApi.NewSystem(templates.System, RecordApi.UniqueName(name));
            body["classCode"] = classCode;
            body["ownerName"] = owner;
            Assert.Equal(HttpStatusCode.Created, (await editor.Client.PostAsJsonAsync("/api/v1/systems", body)).StatusCode);
        }

        var first = await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems?owner={Uri.EscapeDataString(owner)}&pageSize=2");
        var second = await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems?owner={Uri.EscapeDataString(owner)}&pageSize=2&page=2");
        var classB = await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems?owner={Uri.EscapeDataString(owner)}&class=b&type=vended&template={templates.System}");

        Assert.Equal(3, first!["total"]!.GetValue<int>());
        Assert.Equal(["alpha", "Bravo"], first["items"]!.AsArray().Select(i => i!["name"]!.GetValue<string>().Split(' ')[0]));
        Assert.Equal(["Charlie"], second!["items"]!.AsArray().Select(i => i!["name"]!.GetValue<string>().Split(' ')[0]));
        Assert.Equal(2, second["page"]!.GetValue<int>());
        Assert.Equal(2, classB!["total"]!.GetValue<int>());
        Assert.Equal("Vended System", classB["items"]![0]!["templateName"]!.GetValue<string>());
    }

    [Fact]
    public async Task The_list_finds_a_system_by_part_of_an_alias_ignoring_case_and_names_its_aliases()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var alias = RecordApi.UniqueName("HRIS");
        var body = RecordApi.NewSystem(templates.System, RecordApi.UniqueName("Harbor HR"));
        body["aliases"] = new JsonArray("Harbor", alias);
        Assert.Equal(HttpStatusCode.Created, (await editor.Client.PostAsJsonAsync("/api/v1/systems", body)).StatusCode);
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var page = await reader.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems?q={Uri.EscapeDataString($"  {alias[2..].ToLowerInvariant()}  ")}");

        var item = Assert.Single(page!["items"]!.AsArray())!;
        Assert.Equal(body["name"]!.GetValue<string>(), item["name"]!.GetValue<string>());
        Assert.Equal(["Harbor", alias], item["aliases"]!.AsArray().Select(a => a!.GetValue<string>()));
    }

    [Fact]
    public async Task List_items_count_certificates_and_secrets_expiring_within_30_days_and_name_the_soonest_date()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        // The UTC day by the app's own clock, which is what the list counts from.
        var today = DateOnly.FromDateTime(factory.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime);
        var body = RecordApi.NewSystem(templates.System, RecordApi.UniqueName("Keystone Access"));
        body["extraFields"] = new JsonArray(new JsonObject
        {
            ["key"] = "certificates",
            ["section"] = "overview",
            ["label"] = "Certificates",
            ["type"] = "list",
            ["settings"] = new JsonObject { ["itemType"] = "certificate" },
        });
        body["values"] = new JsonObject
        {
            ["certificates"] = new JsonArray(
                new JsonObject { ["subject"] = "keystone-mgmt", ["expiresOn"] = today.AddDays(30).ToString("yyyy-MM-dd") },
                new JsonObject { ["subject"] = "keystone-app", ["expiresOn"] = today.AddDays(6).ToString("yyyy-MM-dd") },
                new JsonObject { ["subject"] = "keystone-int", ["expiresOn"] = today.AddDays(31).ToString("yyyy-MM-dd") }),
        };
        Assert.Equal(HttpStatusCode.Created, (await editor.Client.PostAsJsonAsync("/api/v1/systems", body)).StatusCode);

        var page = await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems?q={Uri.EscapeDataString(body["name"]!.GetValue<string>())}");

        var item = Assert.Single(page!["items"]!.AsArray())!;
        Assert.Equal(2, item["expiringSoon"]!.GetValue<int>());
        Assert.Equal(today.AddDays(6).ToString("yyyy-MM-dd"), item["soonestExpiry"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_name_filter_over_100_characters_is_a_validation_problem_at_q()
    {
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var errors = await (await reader.Client.GetAsync($"/api/v1/systems?q={new string('x', 101)}")).ErrorsAsync();

        Assert.Equal(["Use at most 100 characters."], errors["q"]);
    }

    [Fact]
    public async Task Bad_paging_is_a_validation_problem_at_page_and_page_size()
    {
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var errors = await (await reader.Client.GetAsync("/api/v1/systems?page=0&pageSize=201")).ErrorsAsync();

        Assert.Equal(["Use a page number of 1 or more."], errors["page"]);
        Assert.Equal(["Use a page size from 1 to 200."], errors["pageSize"]);
    }

    [Fact]
    public async Task An_unknown_system_is_404()
    {
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var response = await reader.Client.GetAsync($"/api/v1/systems/{Guid.NewGuid()}");

        Assert.Equal("This system does not exist.", await response.ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Readers_cannot_create_systems()
    {
        var templates = await factory.ReferenceDataAsync();
        var reader = await ApiSession.WithRoleAsync(factory, Roles.Reader);

        var response = await reader.Client.PostAsJsonAsync("/api/v1/systems", RecordApi.NewSystem(templates.System));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Creating_a_system_needs_the_antiforgery_token()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        editor.SendXsrfHeader = false;

        var response = await editor.Client.PostAsJsonAsync("/api/v1/systems", RecordApi.NewSystem(templates.System));

        Assert.Equal(AntiforgeryMiddleware.Title, await response.ProblemTitleAsync(HttpStatusCode.BadRequest));
    }
}
