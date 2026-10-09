using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Api.Users;

namespace Vitals.Api.Tests;

/// <summary>Changing your own password (the admin screens spec, 3.7): the account menu's "Change your password".</summary>
public class OwnPasswordTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task Changing_your_password_keeps_this_session_and_ends_the_others()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("own"), Roles.Reader);
        var laptop = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);
        var phone = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);

        var response = await laptop.Client.PostAsJsonAsync("/api/v1/me/password", new { currentPassword = VitalsApiFactory.UserPassword, newPassword = "My-Own-Choice-77" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await laptop.Client.GetAsync("/api/v1/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await laptop.Client.PutAsJsonAsync("/api/v1/me/preferences", new JsonObject { ["theme"] = "dark" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.Client.GetAsync("/api/v1/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await (await ApiSession.StartAsync(factory)).LoginAsync(user.UserName!, VitalsApiFactory.UserPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await (await ApiSession.StartAsync(factory)).LoginAsync(user.UserName!, "My-Own-Choice-77")).StatusCode);
    }

    [Fact]
    public async Task The_change_is_audited_as_the_person_without_the_password()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("audited"), Roles.Editor);
        var session = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);
        await session.Client.PostAsJsonAsync("/api/v1/me/password", new { currentPassword = VitalsApiFactory.UserPassword, newPassword = "My-Own-Choice-78" });
        var admin = await ApiSession.AdminAsync(factory);

        var events = (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?entityType=User&entityId={user.Id}&action=update"))!["items"]!.AsArray();

        var change = Assert.Single(events)!;
        Assert.Equal(user.Id, change["userId"]!.GetValue<Guid>());
        Assert.True(change["changes"]!["password"]!["redacted"]!.GetValue<bool>());
        Assert.DoesNotContain("My-Own-Choice-78", change.ToJsonString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_wrong_current_password_a_repeat_and_a_weak_one_are_refused()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("refused"), Roles.Reader);
        var session = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);

        var wrong = await session.Client.PostAsJsonAsync("/api/v1/me/password", new { currentPassword = "not-my-password", newPassword = "My-Own-Choice-79" });
        var same = await session.Client.PostAsJsonAsync("/api/v1/me/password", new { currentPassword = VitalsApiFactory.UserPassword, newPassword = VitalsApiFactory.UserPassword });
        var weak = await session.Client.PostAsJsonAsync("/api/v1/me/password", new { currentPassword = VitalsApiFactory.UserPassword, newPassword = "short" });
        var empty = await session.Client.PostAsJsonAsync("/api/v1/me/password", new { currentPassword = "", newPassword = "" });

        Assert.Equal([UserAdministration.WrongCurrentPasswordMessage], (await wrong.ErrorsAsync())["currentPassword"]);
        Assert.Equal([UserAdministration.SamePasswordMessage], (await same.ErrorsAsync())["newPassword"]);
        Assert.Contains("Passwords must be at least 12 characters.", (await weak.ErrorsAsync())["newPassword"]);
        Assert.Equal(["currentPassword", "newPassword"], (await empty.ErrorsAsync()).Keys.Order(StringComparer.Ordinal));
        Assert.Equal(HttpStatusCode.OK, (await session.Client.GetAsync("/api/v1/me")).StatusCode);
    }

    [Fact]
    public async Task Wrong_current_passwords_count_towards_the_lockout()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("guessed"), Roles.Reader);
        var session = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            await session.Client.PostAsJsonAsync("/api/v1/me/password", new { currentPassword = "a-wrong-guess", newPassword = "My-Own-Choice-80" });
        }

        var fifth = await session.Client.PostAsJsonAsync("/api/v1/me/password", new { currentPassword = "a-wrong-guess", newPassword = "My-Own-Choice-80" });
        var right = await session.Client.PostAsJsonAsync("/api/v1/me/password", new { currentPassword = VitalsApiFactory.UserPassword, newPassword = "My-Own-Choice-80" });

        Assert.Equal([UserAdministration.LockedOutMessage], (await fifth.ErrorsAsync())["currentPassword"]);
        Assert.Equal([UserAdministration.LockedOutMessage], (await right.ErrorsAsync())["currentPassword"]);
    }
}
