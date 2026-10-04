using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Tests.Support;
using Vitals.Core.Fields;

namespace Vitals.Api.Tests;

public class LookupEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task Everyone_gets_every_value_inactive_ones_included_with_the_version()
    {
        var own = factory.With();
        await own.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(own);
        var read = await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/lookups/environment");
        var legacy = RecordApi.UniqueName("Legacy").Replace(' ', '-');
        var values = read!["values"]!.AsArray();
        values.Add(new JsonObject { ["code"] = legacy, ["label"] = "Legacy", ["sortOrder"] = 99, ["isActive"] = false, ["reviewCycleDays"] = null, ["inverseLabel"] = null });
        var saved = await admin.Client.PutAsJsonAsync("/api/v1/lookups/Environment", new { values, expectedVersion = read["version"]!.GetValue<long>() });
        var reader = await ApiSession.WithRoleAsync(own, Roles.Reader);

        var list = await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/lookups/ENVIRONMENT");

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal("Environment", list!["category"]!.GetValue<string>());
        Assert.Equal(read["version"]!.GetValue<long>() + 1, list["version"]!.GetValue<long>());
        Assert.Contains(list["values"]!.AsArray(), v => v!["code"]!.GetValue<string>() == "Production" && v["isActive"]!.GetValue<bool>());
        Assert.Contains(list["values"]!.AsArray(), v => v!["code"]!.GetValue<string>() == legacy && !v["isActive"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Replacing_needs_the_version_that_was_read()
    {
        var own = factory.With();
        await own.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(own);
        var read = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/lookups/SystemClass"))!;
        var request = new { values = read["values"], expectedVersion = read["version"]!.GetValue<long>() };

        var saved = await admin.Client.PutAsJsonAsync("/api/v1/lookups/SystemClass", request);
        var stale = await admin.Client.PutAsJsonAsync("/api/v1/lookups/SystemClass", request);

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(read["version"]!.GetValue<long>() + 1, (await saved.JsonAsync())["version"]!.GetValue<long>());
        var problem = await stale.ProblemAsync(HttpStatusCode.Conflict);
        Assert.Equal("Someone else changed these values. Reload them and try again.", problem["title"]!.GetValue<string>());
        Assert.Equal(read["version"]!.GetValue<long>() + 1, problem["currentVersion"]!.GetValue<long>());
    }

    [Fact]
    public async Task A_code_in_use_cannot_be_deleted()
    {
        var templates = await factory.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(factory);
        await admin.CreateSystemAsync(templates.System);
        var read = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/lookups/SystemType"))!;
        var withoutVended = new JsonArray(read["values"]!.AsArray().Where(v => v!["code"]!.GetValue<string>() != "Vended").Select(v => v!.DeepClone()).ToArray());

        var response = await admin.Client.PutAsJsonAsync("/api/v1/lookups/SystemType", new { values = withoutVended, expectedVersion = read["version"]!.GetValue<long>() });

        var problem = await response.ProblemAsync(HttpStatusCode.Conflict);
        Assert.Equal("Vended is in use, so it can't be deleted. Deactivate it instead.", problem["title"]!.GetValue<string>());
        Assert.False(problem.ContainsKey("currentVersion"));
        Assert.Equal(read.ToJsonString(), (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/lookups/SystemType"))!.ToJsonString());
    }

    [Fact]
    public async Task Validation_errors_come_back_at_the_documented_paths()
    {
        await factory.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(factory);
        var read = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/lookups/LinkType"))!;

        var errors = await (await admin.Client.PutAsJsonAsync("/api/v1/lookups/LinkType", new
        {
            values = new[]
            {
                new { code = "depends-on", label = "Depends on", sortOrder = 10, isActive = true, reviewCycleDays = (int?)null, inverseLabel = (string?)null },
                new { code = "DEPENDS-ON", label = "", sortOrder = 20, isActive = true, reviewCycleDays = (int?)30, inverseLabel = (string?)"Required by" },
            },
            expectedVersion = read["version"]!.GetValue<long>(),
        })).ErrorsAsync();

        Assert.Equal(["Enter the label for the other end of the link."], errors["values[0].inverseLabel"]);
        Assert.Equal(["Two values share this code."], errors["values[1].code"]);
        Assert.Equal(["Enter a label."], errors["values[1].label"]);
        Assert.Equal(["Only system classes have a review cycle."], errors["values[1].reviewCycleDays"]);
    }

    [Fact]
    public async Task A_replace_that_leaves_out_the_version_or_a_member_or_sends_null_values_is_a_bad_request()
    {
        var admin = await ApiSession.AdminAsync(factory);

        var nullValues = await admin.Client.PutAsJsonAsync("/api/v1/lookups/SystemType", new { values = (object?)null, expectedVersion = 0 });
        var noVersion = await admin.Client.PutAsJsonAsync("/api/v1/lookups/SystemType", new { values = Array.Empty<object>() });
        var noIsActive = await admin.Client.PutAsJsonAsync("/api/v1/lookups/SystemType", new
        {
            values = new[] { new { code = "Vended", label = "Vended", sortOrder = 10, reviewCycleDays = (int?)null, inverseLabel = (string?)null } },
            expectedVersion = 0,
        });

        var nullValueErrors = await nullValues.ErrorsAsync();
        Assert.Equal(["values"], nullValueErrors.Keys);
        Assert.Equal(["Send the category's values."], nullValueErrors["values"]);
        Assert.Equal(HttpStatusCode.BadRequest, noVersion.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noIsActive.StatusCode);
    }

    [Fact]
    public void Missing_values_are_a_problem_of_the_request_and_an_empty_list_is_not()
    {
        var missing = new ReplaceLookupsRequest { Values = null!, ExpectedVersion = 0 };
        var empty = new ReplaceLookupsRequest { Values = [], ExpectedVersion = 0 };

        Assert.Equal(new FieldError("values", "Send the category's values."), Assert.Single(missing.Problems()));
        Assert.Empty(empty.Problems());
    }

    [Fact]
    public async Task A_null_item_in_values_is_refused_at_its_index()
    {
        var admin = await ApiSession.AdminAsync(factory);

        var errors = await (await admin.Client.PutAsJsonAsync("/api/v1/lookups/SystemType", new { values = new object?[] { null }, expectedVersion = 0 })).ErrorsAsync();

        Assert.Equal(["values[0]"], errors.Keys);
        Assert.Equal(["Expected a value."], errors["values[0]"]);
    }

    [Fact]
    public async Task An_unknown_category_is_404()
    {
        var admin = await ApiSession.AdminAsync(factory);

        Assert.Equal("There is no lookup category named 'Colour'.", await (await admin.Client.GetAsync("/api/v1/lookups/Colour")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("There is no lookup category named 'Colour'.", await (await admin.Client.PutAsJsonAsync("/api/v1/lookups/Colour", new { values = Array.Empty<object>(), expectedVersion = 0 })).ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Editors_cannot_replace_lookups_and_administrators_need_the_antiforgery_token()
    {
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var admin = await ApiSession.AdminAsync(factory);
        admin.SendXsrfHeader = false;
        var request = new { values = Array.Empty<object>(), expectedVersion = 0 };

        Assert.Equal(HttpStatusCode.OK, (await editor.Client.GetAsync("/api/v1/lookups/SystemType")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.PutAsJsonAsync("/api/v1/lookups/SystemType", request)).StatusCode);
        Assert.Equal(AntiforgeryMiddleware.Title, await (await admin.Client.PutAsJsonAsync("/api/v1/lookups/SystemType", request)).ProblemTitleAsync(HttpStatusCode.BadRequest));
    }
}
