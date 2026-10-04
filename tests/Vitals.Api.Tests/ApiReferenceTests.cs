using System.Net;
using Microsoft.AspNetCore.Hosting;
using Vitals.Api.Auth;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class ApiReferenceTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Theory]
    [InlineData("/openapi/v1.json")]
    [InlineData("/scalar/")]
    public async Task Outside_development_only_administrators_see_the_reference(string path)
    {
        var reader = await factory.CreateUserAsync(FactoryExtensions.NewUserName("reader"), Roles.Reader);
        var readerSession = await ApiSession.SignInAsync(factory, reader.UserName!, VitalsApiFactory.UserPassword);

        Assert.Equal(HttpStatusCode.NotFound, (await new ApiSession(factory).Client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await readerSession.Client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await (await ApiSession.AdminAsync(factory)).Client.GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task The_openapi_document_describes_the_api()
    {
        var admin = await ApiSession.AdminAsync(factory);

        var document = await admin.Client.GetStringAsync("/openapi/v1.json");

        Assert.Contains("/api/v1/field-types", document, StringComparison.Ordinal);
        Assert.Contains("/api/v1/auth/login", document, StringComparison.Ordinal);
        Assert.Contains("/api/v1/users/{id}/reset-password", document, StringComparison.Ordinal);
        Assert.Contains("\"System\"", document, StringComparison.Ordinal);
        Assert.Contains("\"Fields\"", document, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/openapi/v1.json")]
    [InlineData("/scalar/")]
    public async Task Everyone_sees_the_reference_when_it_is_published_to_everyone(string path)
    {
        var open = factory.With(("Api:PublishReference", "Everyone"));

        Assert.Equal(HttpStatusCode.OK, (await new ApiSession(open).Client.GetAsync(path)).StatusCode);
    }

    [Theory]
    [InlineData("/openapi/v1.json")]
    [InlineData("/scalar/")]
    public async Task Development_publishes_the_reference_to_everyone(string path)
    {
        var development = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:Vitals", DatabaseSetup.InMemoryConnectionString());
        });

        Assert.Equal(HttpStatusCode.OK, (await new ApiSession(development).Client.GetAsync(path)).StatusCode);
    }

    [Fact]
    public void An_unknown_audience_stops_startup()
    {
        var error = Assert.Throws<InvalidOperationException>(() => factory.With(("Api:PublishReference", "Friends")).CreateClient());

        Assert.Equal("Api:PublishReference must be Everyone, Administrators or Nobody, not 'Friends'.", error.Message);
    }
}
