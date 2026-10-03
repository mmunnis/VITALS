using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Vitals.Api.Tests;

public class FoundationEndpointsTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Health_reports_ok()
    {
        var health = await factory.CreateClient().GetFromJsonAsync<HealthResponse>("/api/v1/health");
        Assert.Equal("ok", health!.Status);
    }

    [Fact]
    public async Task Field_types_lists_every_registered_type()
    {
        var types = await factory.CreateClient().GetFromJsonAsync<List<FieldTypeSummary>>("/api/v1/field-types");
        Assert.Equal(17, types!.Count);
        Assert.Contains(types, t => t.Key == "secret" && t.IsSensitive);
        var list = types.Single(t => t.Key == "list");
        Assert.NotNull(list.SettingsSchema["properties"]?["itemType"]);
    }

    [Fact]
    public async Task OpenApi_document_is_published()
    {
        var response = await factory.CreateClient().GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("/api/v1/field-types", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Scalar_reference_is_served_in_development()
    {
        var response = await factory.CreateClient().GetAsync("/scalar");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
