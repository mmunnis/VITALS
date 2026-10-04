using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class ProductionBehaviourTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private const string SecretDetail = "very-secret-internal-detail";

    /// <summary>Production, with an in-memory database and keys, since a test has no real ones.</summary>
    private WebApplicationFactory<Program> Production(params (string Key, string? Value)[] settings) => factory
        .With(settings)
        .WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:Vitals", DatabaseSetup.InMemoryConnectionString());
            builder.ConfigureTestServices(services =>
            {
                services.AddDataProtection().UseEphemeralDataProtectionProvider();
                services.AddSingleton<IStartupFilter, ThrowingEndpointStartupFilter>();
            });
        });

    [Theory]
    [InlineData("/openapi/v1.json")]
    [InlineData("/scalar/")]
    public async Task The_api_reference_is_hidden_from_anonymous_users(string path)
    {
        var response = await new ApiSession(Production()).Client.GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("/openapi/v1.json")]
    [InlineData("/scalar/")]
    public async Task Administrators_can_read_the_api_reference(string path)
    {
        var admin = await ApiSession.AdminAsync(Production());

        var response = await admin.Client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Nobody_can_read_the_api_reference_when_it_is_switched_off()
    {
        var admin = await ApiSession.AdminAsync(Production(("Api:PublishReference", "Nobody")));

        var response = await admin.Client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task An_unhandled_exception_returns_a_problem_details_500_without_the_message()
    {
        var response = await new ApiSession(Production()).Client.GetAsync("/__test/throw");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(SecretDetail, body, StringComparison.Ordinal);
        Assert.DoesNotContain(nameof(InvalidOperationException), body, StringComparison.Ordinal);
    }

    /// <summary>Adds an endpoint that throws, after the application's own pipeline, so its exception handling applies.</summary>
    private sealed class ThrowingEndpointStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.Map("/__test/throw", branch => branch.Run(_ => throw new InvalidOperationException(SecretDetail)));
        };
    }
}
