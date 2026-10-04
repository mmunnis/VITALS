using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class FoundationEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    /// <summary>Development, with an in-memory database instead of the developer's file.</summary>
    private WebApplicationFactory<Program> Development => factory.WithWebHostBuilder(builder =>
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Vitals", DatabaseSetup.InMemoryConnectionString());
    });

    [Fact]
    public async Task Health_reports_ok_to_anyone()
    {
        var health = await factory.CreateClient().GetFromJsonAsync<HealthResponse>("/api/v1/health");
        Assert.Equal("ok", health!.Status);
    }

    [Fact]
    public async Task Field_types_need_a_signed_in_user()
    {
        var response = await new ApiSession(factory).Client.GetAsync("/api/v1/field-types");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Field_types_lists_every_registered_type()
    {
        var types = await (await ReaderAsync()).Client.GetFromJsonAsync<List<FieldTypeSummary>>("/api/v1/field-types");
        Assert.Equal(17, types!.Count);
        Assert.Contains(types, t => t.Key == "secret" && t.IsSensitive);
        var list = types.Single(t => t.Key == "list");
        Assert.NotNull(list.SettingsSchema["properties"]?["itemType"]);
        Assert.Equal("object", list.SettingsSchema["type"]?.GetValue<string>());
        Assert.False(list.SettingsSchema["additionalProperties"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Every_settings_schema_is_a_closed_object()
    {
        var types = await (await ReaderAsync()).Client.GetFromJsonAsync<List<FieldTypeSummary>>("/api/v1/field-types");
        Assert.All(types!, t =>
        {
            Assert.Equal("object", t.SettingsSchema["type"]?.GetValue<string>());
            Assert.False(t.SettingsSchema["additionalProperties"]!.GetValue<bool>());
        });
    }

    [Fact]
    public async Task OpenApi_document_is_published_in_development()
    {
        var response = await Development.CreateClient().GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var document = await response.Content.ReadAsStringAsync();
        Assert.Contains("/api/v1/field-types", document, StringComparison.Ordinal);
        Assert.Contains("\"System\"", document, StringComparison.Ordinal);
        Assert.Contains("\"Fields\"", document, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Scalar_reference_is_served_in_development()
    {
        var response = await Development.CreateClient().GetAsync("/scalar/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task An_unknown_api_route_returns_a_problem_details_404()
    {
        var response = await factory.CreateClient().GetAsync("/api/v1/nope");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task A_wrong_method_returns_a_problem_details_405()
    {
        var response = await factory.CreateClient().PostAsync("/api/v1/health", content: null);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    private async Task<ApiSession> ReaderAsync()
    {
        var reader = await factory.CreateUserAsync(FactoryExtensions.NewUserName("reader"), Roles.Reader);
        return await ApiSession.SignInAsync(factory, reader.UserName!, VitalsApiFactory.UserPassword);
    }
}
