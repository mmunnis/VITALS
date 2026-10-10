using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Tests.Support;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests;

public class UserAuditTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task A_new_account_is_recorded_with_its_roles_and_never_its_password()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var me = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/me"))!;
        var userName = FactoryExtensions.NewUserName("audit");

        var created = await (await admin.Client.PostAsJsonAsync("/api/v1/users", new { userName, displayName = "Jordan Lee", password = VitalsApiFactory.UserPassword, roles = new[] { "Editor" } })).JsonAsync();

        var account = Assert.Single(await EventsAsync(admin, $"entityType=User&entityId={created.Id()}"))!;
        Assert.Equal(("create", me.Id()), (account["action"]!.GetValue<string>(), account["userId"]!.GetValue<Guid>()));
        var changes = account["changes"]!.AsObject();
        Assert.Equal(userName, changes["userName"]!["new"]!.GetValue<string>());
        Assert.True(changes["password"]!["redacted"]!.GetValue<bool>());
        Assert.All(new[] { "passwordHash", "securityStamp", "normalizedUserName" }, name => Assert.False(changes.ContainsKey(name), name));
        var role = Assert.Single(await EventsAsync(admin, "entityType=UserRole"), e => e!["entityId"]!.GetValue<string>().StartsWith($"{created.Id()}/", StringComparison.Ordinal))!;
        Assert.Equal(("create", "Editor"), (role["action"]!.GetValue<string>(), role["changes"]!["role"]!["new"]!.GetValue<string>()));
        Assert.DoesNotContain(await HashOfAsync(userName), await admin.Client.GetStringAsync("/api/v1/audit?pageSize=200"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Changing_roles_the_email_and_deactivating_are_recorded()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("roles"), "Editor");

        var updated = await admin.Client.PutAsJsonAsync($"/api/v1/users/{user.Id}", new { displayName = user.DisplayName, email = "roles@riverton.example", roles = new[] { "Reader" }, isActive = false });

        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var account = Assert.Single(await EventsAsync(admin, $"entityType=User&entityId={user.Id}&action=update"))!;
        Assert.Equal((true, false), (account["changes"]!["isActive"]!["old"]!.GetValue<bool>(), account["changes"]!["isActive"]!["new"]!.GetValue<bool>()));
        Assert.Equal("roles@riverton.example", account["changes"]!["email"]!["new"]!.GetValue<string>());
        var roles = (await EventsAsync(admin, "entityType=UserRole")).Where(e => e!["entityId"]!.GetValue<string>().StartsWith($"{user.Id}/", StringComparison.Ordinal)).ToList();
        Assert.Contains(roles, e => e!["action"]!.GetValue<string>() == "delete" && e["changes"]!["role"]!["old"]!.GetValue<string>() == "Editor");
        Assert.Contains(roles, e => e!["action"]!.GetValue<string>() == "create" && e["changes"]!["role"]!["new"]!.GetValue<string>() == "Reader");
    }

    [Fact]
    public async Task Every_password_reset_is_recorded_as_a_password_reset()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("reset"), "Reader");

        Assert.Equal(HttpStatusCode.OK, (await admin.Client.PostAsJsonAsync($"/api/v1/users/{user.Id}/reset-password", new { newPassword = "A-New-Password-42" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.PostAsJsonAsync($"/api/v1/users/{user.Id}/reset-password", new { newPassword = "Another-Password-43" })).StatusCode);

        var resets = await EventsAsync(admin, $"entityType=User&entityId={user.Id}&action=passwordReset");
        Assert.Equal(2, resets.Count);
        var adminId = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/me"))!.Id();
        Assert.All(resets, e => Assert.Equal((adminId, user.Id.ToString()), (e!["userId"]!.GetValue<Guid>(), e["entityId"]!.GetValue<string>())));
        Assert.Equal(resets.Count, (await EventsAsync(admin, "action=passwordReset")).Count(e => e!["entityId"]!.GetValue<string>() == user.Id.ToString()));
        Assert.All(resets, e => Assert.True(e!["changes"]!["password"]!["redacted"]!.GetValue<bool>()));
        Assert.DoesNotContain(await HashOfAsync(user.UserName!), await admin.Client.GetStringAsync($"/api/v1/audit?entityId={user.Id}"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sign_ins_sign_outs_failed_sign_ins_and_the_lockout_are_sign_in_activity_not_updates()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("lock"), "Reader");
        var signedIn = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);
        Assert.Equal(HttpStatusCode.NoContent, (await signedIn.Client.PostAsync("/api/v1/auth/logout", content: null)).StatusCode);
        var stranger = await ApiSession.StartAsync(factory);
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            await stranger.LoginAsync(user.UserName!, "Wrong-Password-1");
        }

        var events = await EventsAsync(admin, $"entityType=User&entityId={user.Id}");
        Assert.Equal(
            ["lockout", "wrongPassword", "wrongPassword", "wrongPassword", "wrongPassword", "signOut", "signIn", "create"],
            events.Select(e => e!["action"]!.GetValue<string>()));
        Assert.All(events.SkipLast(1), e => Assert.Equal((user.Id, user.DisplayName), (e!["userId"]!.GetValue<Guid>(), e["userName"]!.GetValue<string>())));
        Assert.Equal(4, events[1]!["changes"]!["failures"]!.GetValue<int>());
        Assert.NotNull(events[0]!["changes"]!["until"]);
    }

    private static async Task<List<JsonNode?>> EventsAsync(ApiSession admin, string query) =>
        [.. (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?pageSize=200&{query}"))!["items"]!.AsArray()];

    private async Task<string> HashOfAsync(string userName)
    {
        using var scope = factory.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<UserManager<VitalsUser>>().FindByNameAsync(userName))!.PasswordHash!;
    }
}
