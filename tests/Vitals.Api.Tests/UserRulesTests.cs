using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Tests.Support;
using Vitals.Api.Users;
using Vitals.Data;
using Vitals.Data.Entities;
using Vitals.Data.Settings;

namespace Vitals.Api.Tests;

/// <summary>
/// The rules an Administrator's changes to accounts keep (the admin screens spec, 3.2, 3.5 and 3.7): not your own
/// account, never without an active Administrator, one account an email address, and passwords VITALS makes itself.
/// </summary>
public partial class UserRulesTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task An_administrator_cannot_deactivate_their_own_account_or_remove_their_own_administrator_role()
    {
        var fresh = factory.With();
        await fresh.CreateUserAsync("second-admin", Roles.Administrator);
        var admin = await ApiSession.AdminAsync(fresh);
        var me = await admin.Client.GetFromJsonAsync<MeResponse>("/api/v1/me");

        var deactivate = await admin.Client.PutAsJsonAsync($"/api/v1/users/{me!.Id}", new { displayName = "Administrator", email = (string?)null, roles = new[] { "Reader", "Editor", "Administrator" }, isActive = false });
        var demote = await admin.Client.PutAsJsonAsync($"/api/v1/users/{me.Id}", new { displayName = "Administrator", email = (string?)null, roles = new[] { "Reader", "Editor" }, isActive = true });
        var rename = await admin.Client.PutAsJsonAsync($"/api/v1/users/{me.Id}", new { displayName = "Marcus Lee", email = "marcus.lee@riverton.example", roles = new[] { "Reader", "Editor", "Administrator" }, isActive = true });

        Assert.Equal(UserAdministration.OwnAccountMessage, await deactivate.ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal(UserAdministration.OwnRoleMessage, await demote.ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal(HttpStatusCode.OK, rename.StatusCode);
        Assert.Equal(("Marcus Lee", "marcus.lee@riverton.example"), ((await admin.Client.GetFromJsonAsync<MeResponse>("/api/v1/me"))!.DisplayName, (await admin.Client.GetFromJsonAsync<MeResponse>("/api/v1/me"))!.Email));
    }

    [Fact]
    public async Task The_last_active_administrator_is_kept_whoever_asks()
    {
        var fresh = factory.With();
        await ApiSession.AdminAsync(fresh);
        using var scope = fresh.Services.CreateScope();
        var services = scope.ServiceProvider;
        var users = services.GetRequiredService<UserManager<VitalsUser>>();
        var only = await users.FindByNameAsync("admin");

        // Someone who is no longer an Administrator, as when another Administrator's account changed meanwhile.
        var someoneElse = new UserAdministration(users, services.GetRequiredService<SignInManager<VitalsUser>>(), services.GetRequiredService<VitalsDbContext>(), TimeProvider.System, new ActingUser(Guid.CreateVersion7()), services.GetRequiredService<SignInSettingsService>());
        var demote = await someoneElse.UpdateAsync(only!.Id, new UpdateUserRequest { DisplayName = "Administrator", Email = null, Roles = ["Editor"], IsActive = true });
        var deactivate = await someoneElse.UpdateAsync(only.Id, new UpdateUserRequest { DisplayName = "Administrator", Email = null, Roles = ["Administrator"], IsActive = false });

        Assert.Equal((OperationStatus.Conflict, UserAdministration.LastAdministratorMessage), (demote.Status, demote.Message));
        Assert.Equal((OperationStatus.Conflict, UserAdministration.LastAdministratorMessage), (deactivate.Status, deactivate.Message));
    }

    [Fact]
    public async Task An_email_another_account_uses_is_refused_whatever_its_capitals()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var lena = await CreateAsync(admin, FactoryExtensions.NewUserName("lena"), "Lena Brooks", $"{Guid.NewGuid():N}@riverton.example");
        var other = await CreateAsync(admin, FactoryExtensions.NewUserName("other"), "Other Person", null);

        var created = await admin.Client.PostAsJsonAsync("/api/v1/users", new { userName = FactoryExtensions.NewUserName("lena2"), displayName = "Lena Brooks", email = lena.Email!.ToUpperInvariant(), roles = new[] { "Reader" } });
        var updated = await admin.Client.PutAsJsonAsync($"/api/v1/users/{other.Id}", new { displayName = "Other Person", email = $" {lena.Email} ", roles = new[] { "Reader" }, isActive = true });
        var kept = await admin.Client.PutAsJsonAsync($"/api/v1/users/{lena.Id}", new { displayName = "Lena Brooks", email = lena.Email.ToUpperInvariant(), roles = new[] { "Reader" }, isActive = true });

        var message = $"Lena Brooks’s account already uses {lena.Email}. Capitals don’t count: each account needs its own address.";
        Assert.Equal([message], (await created.ErrorsAsync())["email"]);
        Assert.Equal([message], (await updated.ErrorsAsync())["email"]);
        Assert.Equal(HttpStatusCode.OK, kept.StatusCode);
    }

    [Fact]
    public async Task A_new_account_without_a_password_gets_one_made_for_it_and_shown_once()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var userName = FactoryExtensions.NewUserName("grace");

        var response = await admin.Client.PostAsJsonAsync("/api/v1/users", new { userName, displayName = "Grace Liu", email = (string?)null, roles = new[] { "Reader" } });
        var given = await admin.Client.PostAsJsonAsync("/api/v1/users", new { userName = FactoryExtensions.NewUserName("given"), displayName = "Given", password = VitalsApiFactory.UserPassword, roles = new[] { "Reader" } });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var created = await response.Content.ReadFromJsonAsync<CreatedUserResponse>();
        Assert.Matches(GeneratedPassword(), created!.Password!);
        Assert.Equal(userName, created.UserName);
        Assert.Equal(["Reader"], created.Roles);
        Assert.Null((await given.Content.ReadFromJsonAsync<CreatedUserResponse>())!.Password);
        Assert.DoesNotContain(created.Password!, await admin.Client.GetStringAsync($"/api/v1/users/{created.Id}"), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, (await (await ApiSession.StartAsync(factory)).LoginAsync(userName, created.Password!)).StatusCode);
    }

    [Fact]
    public async Task A_reset_without_a_password_makes_one_and_shows_it_once()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("dana"), Roles.Editor);
        var admin = await ApiSession.AdminAsync(factory);

        var made = await admin.Client.PostAsJsonAsync($"/api/v1/users/{user.Id}/reset-password", new { });
        var given = await admin.Client.PostAsJsonAsync($"/api/v1/users/{user.Id}/reset-password", new { newPassword = "Brand-New-Pass2" });

        Assert.Equal(HttpStatusCode.OK, made.StatusCode);
        Assert.True(made.Headers.CacheControl?.NoStore);
        var password = (await made.Content.ReadFromJsonAsync<PasswordResetResponse>())!.Password!;
        Assert.Matches(GeneratedPassword(), password);
        Assert.Null((await given.Content.ReadFromJsonAsync<PasswordResetResponse>())!.Password);
        Assert.Equal(HttpStatusCode.Unauthorized, (await (await ApiSession.StartAsync(factory)).LoginAsync(user.UserName!, password)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await (await ApiSession.StartAsync(factory)).LoginAsync(user.UserName!, "Brand-New-Pass2")).StatusCode);
    }

    [Fact]
    public async Task An_administrator_cannot_reset_their_own_password()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var me = await admin.Client.GetFromJsonAsync<MeResponse>("/api/v1/me");

        var reset = await admin.Client.PostAsJsonAsync($"/api/v1/users/{me!.Id}/reset-password", new { });

        Assert.Equal(UserAdministration.OwnResetMessage, await reset.ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.GetAsync("/api/v1/me")).StatusCode);
    }

    [Fact]
    public void Made_passwords_are_three_words_and_a_number_and_keep_the_password_rules()
    {
        var made = Enumerable.Range(0, 200).Select(_ => PasswordGenerator.Generate()).ToList();

        Assert.All(made, password => Assert.Matches(GeneratedPassword(), password));
        Assert.Equal(200, made.Distinct(StringComparer.Ordinal).Count());
        Assert.True(PasswordGenerator.Words.Count >= 1000, "Too few words to choose from.");
        Assert.Equal(PasswordGenerator.Words.Count, PasswordGenerator.Words.Distinct(StringComparer.Ordinal).Count());
        Assert.All(PasswordGenerator.Words, word => Assert.Matches("^[a-z]{4,7}$", word));
    }

    [Fact]
    public async Task Everyone_can_see_who_the_active_administrators_are()
    {
        var fresh = factory.With();
        var sam = await fresh.CreateUserAsync("swhitaker", Roles.Administrator);
        var gone = await fresh.CreateUserAsync("gone-admin", Roles.Administrator);
        using (var scope = fresh.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<VitalsUser>>();
            var stored = await users.FindByIdAsync(sam.Id.ToString());
            stored!.DisplayName = "Sam Whitaker";
            stored.Email = "sam.whitaker@riverton.example";
            Assert.True((await users.UpdateAsync(stored)).Succeeded);
            var leaver = await users.FindByIdAsync(gone.Id.ToString());
            leaver!.IsActive = false;
            Assert.True((await users.UpdateAsync(leaver)).Succeeded);
        }

        var reader = await ApiSession.WithRoleAsync(fresh, Roles.Reader);

        var administrators = await reader.Client.GetFromJsonAsync<List<AdministratorResponse>>("/api/v1/administrators");

        Assert.Equal([("Administrator", (string?)null), ("Sam Whitaker", "sam.whitaker@riverton.example")], administrators!.Select(a => (a.DisplayName, a.Email)));
    }

    private static async Task<CreatedUserResponse> CreateAsync(ApiSession admin, string userName, string displayName, string? email)
    {
        var response = await admin.Client.PostAsJsonAsync("/api/v1/users", new { userName, displayName, email, roles = new[] { "Reader" } });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CreatedUserResponse>())!;
    }

    [GeneratedRegex("^[A-Z][a-z]{3,6}-[a-z]{4,7}-[a-z]{4,7}-[1-9][0-9]$")]
    private static partial Regex GeneratedPassword();

    private sealed class ActingUser(Guid id) : ICurrentUser
    {
        public Guid? UserId => id;

        public string DisplayName => "Someone else";
    }
}
