using System.Net;
using System.Net.Http.Json;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class RoleTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Theory]
    [InlineData("/api/v1/me")]
    [InlineData("/api/v1/me/preferences")]
    [InlineData("/api/v1/field-types")]
    [InlineData("/api/v1/users")]
    [InlineData("/api/v1/systems")]
    [InlineData("/api/v1/templates")]
    [InlineData("/api/v1/lookups/SystemType")]
    [InlineData("/api/v1/settings")]
    public async Task Anonymous_requests_get_401(string path)
    {
        var response = await new ApiSession(factory).Client.GetAsync(path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData(Roles.Reader)]
    [InlineData(Roles.Editor)]
    public async Task Only_administrators_manage_users(string role)
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName(role), role);
        var session = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);

        Assert.Equal(HttpStatusCode.Forbidden, (await session.Client.GetAsync("/api/v1/users")).StatusCode);
        var create = await session.Client.PostAsJsonAsync("/api/v1/users", new { userName = "x", displayName = "X", password = "Xx-12345", roles = new[] { "Reader" } });
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await session.Client.GetAsync("/api/v1/me")).StatusCode);
    }

    [Fact]
    public async Task Readers_and_editors_can_read()
    {
        foreach (var role in new[] { Roles.Reader, Roles.Editor })
        {
            var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName(role), role);
            var session = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);

            Assert.Equal(HttpStatusCode.OK, (await session.Client.GetAsync("/api/v1/me")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await session.Client.GetAsync("/api/v1/field-types")).StatusCode);
        }
    }

    [Fact]
    public async Task A_user_without_a_role_is_signed_in_but_forbidden()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("norole"));
        var session = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);

        Assert.Equal(HttpStatusCode.Forbidden, (await session.Client.GetAsync("/api/v1/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await session.Client.GetAsync("/api/v1/field-types")).StatusCode);
    }

    [Fact]
    public async Task Health_antiforgery_and_login_are_open_to_everyone()
    {
        var session = new ApiSession(factory);

        Assert.Equal(HttpStatusCode.OK, (await session.Client.GetAsync("/api/v1/health")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await session.Client.GetAsync("/api/v1/auth/antiforgery")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await session.LoginAsync("admin", VitalsApiFactory.AdminPassword)).StatusCode);
    }
}
