using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data;

namespace Vitals.Api.Tests;

public class AuthSetupTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    public static TheoryData<string?, string, bool> Matrix() => new()
    {
        { null, Policies.CanRead, false },
        { null, Policies.CanEdit, false },
        { null, Policies.CanAdminister, false },
        { Roles.Reader, Policies.CanRead, true },
        { Roles.Reader, Policies.CanEdit, false },
        { Roles.Reader, Policies.CanAdminister, false },
        { Roles.Editor, Policies.CanRead, true },
        { Roles.Editor, Policies.CanEdit, true },
        { Roles.Editor, Policies.CanAdminister, false },
        { Roles.Administrator, Policies.CanRead, true },
        { Roles.Administrator, Policies.CanEdit, true },
        { Roles.Administrator, Policies.CanAdminister, true },
    };

    [Theory]
    [MemberData(nameof(Matrix))]
    public async Task Policies_follow_the_role_hierarchy(string? role, string policy, bool allowed)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, Guid.CreateVersion7().ToString()) };
        if (role is not null)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var user = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
        var authorization = factory.Services.GetRequiredService<IAuthorizationService>();

        Assert.Equal(allowed, (await authorization.AuthorizeAsync(user, policy)).Succeeded);
    }

    [Fact]
    public void Effective_roles_include_the_roles_a_role_implies()
    {
        Assert.Equal([Roles.Reader, Roles.Editor, Roles.Administrator], Roles.Effective(["administrator"]));
        Assert.Equal([Roles.Reader, Roles.Editor], Roles.Effective([Roles.Reader, Roles.Editor]));
        Assert.Empty(Roles.Effective(["Owner"]));
        Assert.Equal([Roles.Reader, Roles.Administrator], Roles.Ordered([" ADMINISTRATOR ", "reader", "Reader", "Owner"]));
    }

    [Fact]
    public void The_apps_model_matches_the_migrations()
    {
        // The app's model is built with Identity's store options, which the design-time tools never see.
        using var scope = factory.Services.CreateScope();

        Assert.False(scope.ServiceProvider.GetRequiredService<VitalsDbContext>().Database.HasPendingModelChanges());
    }

    [Theory]
    [InlineData("Sso")]
    [InlineData("hybrid")]
    public void Single_sign_on_modes_stop_startup_until_they_exist(string mode)
    {
        var error = Assert.Throws<InvalidOperationException>(() => factory.With(("Auth:Mode", mode)).CreateClient());

        Assert.StartsWith("Auth:Mode is ", error.Message, StringComparison.Ordinal);
        Assert.EndsWith("but single sign-on is not available yet (it arrives with sub-project 6). Set Auth:Mode to Local.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_unknown_auth_mode_stops_startup()
    {
        var error = Assert.Throws<InvalidOperationException>(() => factory.With(("Auth:Mode", "Kerberos")).CreateClient());

        Assert.Equal("Auth:Mode must be Local, Sso or Hybrid, not 'Kerberos'.", error.Message);
    }

    [Fact]
    public void Outside_a_request_the_acting_user_is_the_system()
    {
        var user = factory.Services.GetRequiredService<ICurrentUser>();

        Assert.IsType<HttpCurrentUser>(user);
        Assert.Null(user.UserId);
        Assert.Equal("System", user.DisplayName);
    }

    [Fact]
    public void The_signed_in_user_is_the_acting_user()
    {
        var id = Guid.CreateVersion7();
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Name, "mmunnis"), new Claim(VitalsClaims.DisplayName, "Michael Munnis")],
                "Test")),
        };

        var user = new HttpCurrentUser(new HttpContextAccessor { HttpContext = context });

        Assert.Equal(id, user.UserId);
        Assert.Equal("Michael Munnis", user.DisplayName);
    }

    [Fact]
    public void An_anonymous_request_acts_as_the_system()
    {
        var user = new HttpCurrentUser(new HttpContextAccessor { HttpContext = new DefaultHttpContext() });

        Assert.Null(user.UserId);
        Assert.Equal("System", user.DisplayName);
    }

    [Fact]
    public async Task Background_work_acts_as_the_person_who_asked_until_it_is_done()
    {
        var user = new HttpCurrentUser(new HttpContextAccessor());
        var id = Guid.CreateVersion7();

        using (HttpCurrentUser.ActAs(id, "Marcus Lee"))
        {
            await Task.Yield();
            Assert.Equal((id, "Marcus Lee"), (user.UserId, user.DisplayName));
            var elsewhere = await Task.Run(() => (user.UserId, user.DisplayName));
            Assert.Equal((id, "Marcus Lee"), elsewhere);
        }

        Assert.Equal(((Guid?)null, "System"), (user.UserId, user.DisplayName));
    }
}
