using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Tests.Support;
using Vitals.Api.Users;
using Vitals.Data.Entities;
using Vitals.Data.Records;

namespace Vitals.Api.Tests;

public class UserAdministrationTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task An_administrator_creates_a_user_who_can_then_sign_in()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var userName = FactoryExtensions.NewUserName("editor");

        var response = await admin.Client.PostAsJsonAsync("/api/v1/users", new
        {
            userName,
            displayName = "Dana Editor",
            password = VitalsApiFactory.UserPassword,
            roles = new[] { "editor" },
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<UserSummary>();
        Assert.Equal($"/api/v1/users/{created!.Id}", response.Headers.Location?.OriginalString);
        Assert.Equal([Roles.Editor], created.Roles);
        Assert.True(created.IsActive);
        Assert.Equal("Dana Editor", (await admin.Client.GetFromJsonAsync<UserSummary>($"/api/v1/users/{created.Id}"))!.DisplayName);
        var me = await (await ApiSession.SignInAsync(factory, userName, VitalsApiFactory.UserPassword)).Client.GetFromJsonAsync<MeResponse>("/api/v1/me");
        Assert.Equal([Roles.Reader, Roles.Editor], me!.Roles);
    }

    [Fact]
    public async Task Creating_a_user_checks_every_field()
    {
        var admin = await ApiSession.AdminAsync(factory);

        var response = await admin.Client.PostAsJsonAsync("/api/v1/users", new { userName = " ", displayName = "", password = "short", roles = new[] { "Owner" } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["userName", "displayName", "roles[0]", "password"], problem!.Errors.Keys);
        Assert.Equal(["Enter a user name."], problem.Errors["userName"]);
        Assert.Equal(["'Owner' is not a role. Choose Reader, Editor or Administrator."], problem.Errors["roles[0]"]);
        Assert.Contains("Passwords must be at least 12 characters.", problem.Errors["password"]);
    }

    [Fact]
    public async Task A_request_without_a_required_field_is_a_bad_request()
    {
        var admin = await ApiSession.AdminAsync(factory);

        var response = await admin.Client.PostAsJsonAsync("/api/v1/users", new { userName = "noroles", displayName = "No Roles", password = VitalsApiFactory.UserPassword });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_duplicate_user_name_is_a_conflict()
    {
        var admin = await ApiSession.AdminAsync(factory);

        var response = await admin.Client.PostAsJsonAsync("/api/v1/users", new { userName = "ADMIN", displayName = "Second Admin", password = VitalsApiFactory.UserPassword, roles = new[] { "Reader" } });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("A user named ADMIN already exists.", (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
    }

    [Fact]
    public async Task Users_are_listed_by_display_name_one_page_at_a_time()
    {
        var fresh = factory.With();
        await fresh.CreateUserAsync("carol", Roles.Reader);
        await fresh.CreateUserAsync("bob", Roles.Editor);
        var admin = await ApiSession.AdminAsync(fresh);

        var first = await admin.Client.GetFromJsonAsync<PagedResult<UserSummary>>("/api/v1/users?page=1&pageSize=2");
        var second = await admin.Client.GetFromJsonAsync<PagedResult<UserSummary>>("/api/v1/users?page=2&pageSize=2");

        Assert.Equal(3, first!.Total);
        Assert.Equal(["Administrator", "bob (test)"], first.Items.Select(u => u.DisplayName));
        Assert.Equal(["carol (test)"], second!.Items.Select(u => u.DisplayName));
        Assert.Equal([Roles.Administrator], first.Items[0].Roles);
    }

    [Theory]
    [InlineData("page=0", "page")]
    [InlineData("pageSize=0", "pageSize")]
    [InlineData("pageSize=201", "pageSize")]
    public async Task Paging_outside_the_limits_is_invalid(string query, string path)
    {
        var admin = await ApiSession.AdminAsync(factory);

        var response = await admin.Client.GetAsync($"/api/v1/users?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([path], (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!.Errors.Keys);
    }

    [Fact]
    public async Task Changes_to_a_user_apply_to_their_next_request()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("reader"), Roles.Reader);
        var session = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);
        var admin = await ApiSession.AdminAsync(factory);

        var response = await admin.Client.PutAsJsonAsync($"/api/v1/users/{user.Id}", new { displayName = "Renamed Reader", email = (string?)null, roles = new[] { "Editor" }, isActive = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([Roles.Editor], (await response.Content.ReadFromJsonAsync<UserSummary>())!.Roles);
        var me = await session.Client.GetFromJsonAsync<MeResponse>("/api/v1/me");
        Assert.Equal("Renamed Reader", me!.DisplayName);
        Assert.Equal([Roles.Reader, Roles.Editor], me.Roles);
    }

    [Fact]
    public async Task An_administrator_sets_changes_and_clears_an_accounts_email()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var userName = FactoryExtensions.NewUserName("mail");

        var created = await (await admin.Client.PostAsJsonAsync("/api/v1/users", new { userName, displayName = "Marcus Lee", email = " Marcus.Lee@Riverton.example ", password = VitalsApiFactory.UserPassword, roles = new[] { "Editor" } }))
            .Content.ReadFromJsonAsync<UserSummary>();
        var session = await ApiSession.SignInAsync(factory, userName, VitalsApiFactory.UserPassword);
        var changed = await (await admin.Client.PutAsJsonAsync($"/api/v1/users/{created!.Id}", new { displayName = "Marcus Lee", email = "marcus@riverton.example", roles = new[] { "Editor" }, isActive = true }))
            .Content.ReadFromJsonAsync<UserSummary>();
        var cleared = await (await admin.Client.PutAsJsonAsync($"/api/v1/users/{created.Id}", new { displayName = "Marcus Lee", email = " ", roles = new[] { "Editor" }, isActive = true }))
            .Content.ReadFromJsonAsync<UserSummary>();

        Assert.Equal(("Marcus.Lee@Riverton.example", "marcus@riverton.example", null), (created.Email, changed!.Email, cleared!.Email));
        Assert.Null((await admin.Client.GetFromJsonAsync<UserSummary>($"/api/v1/users/{created.Id}"))!.Email);

        // Changing the email address doesn't sign the person out.
        Assert.Equal(HttpStatusCode.OK, (await session.Client.GetAsync("/api/v1/me")).StatusCode);
    }

    [Theory]
    [InlineData("marcus")]
    [InlineData("marcus lee@riverton.example")]
    [InlineData("Marcus <marcus@riverton.example>")]
    public async Task An_email_that_isnt_one_address_is_refused(string email)
    {
        var admin = await ApiSession.AdminAsync(factory);
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("bad-mail"), Roles.Reader);

        var created = await admin.Client.PostAsJsonAsync("/api/v1/users", new { userName = FactoryExtensions.NewUserName("bad-mail"), displayName = "Bad Mail", email, password = VitalsApiFactory.UserPassword, roles = new[] { "Reader" } });
        var updated = await admin.Client.PutAsJsonAsync($"/api/v1/users/{user.Id}", new { displayName = "Bad Mail", email, roles = new[] { "Reader" }, isActive = true });
        var tooLong = await admin.Client.PutAsJsonAsync($"/api/v1/users/{user.Id}", new { displayName = "Bad Mail", email = new string('m', 250) + "@riverton.example", roles = new[] { "Reader" }, isActive = true });

        Assert.Equal(["Enter a valid email address."], (await created.ErrorsAsync())["email"]);
        Assert.Equal(["Enter a valid email address."], (await updated.ErrorsAsync())["email"]);
        Assert.Equal(["Use at most 256 characters."], (await tooLong.ErrorsAsync())["email"]);
    }

    [Fact]
    public async Task An_update_must_say_the_email_even_when_there_is_none()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("no-mail"), Roles.Reader);

        var response = await admin.Client.PutAsJsonAsync($"/api/v1/users/{user.Id}", new { displayName = "No Mail", roles = new[] { "Reader" }, isActive = true });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_deactivated_user_is_signed_out_on_their_next_request()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("leaver"), Roles.Reader);
        var session = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);
        var admin = await ApiSession.AdminAsync(factory);

        var response = await admin.Client.PutAsJsonAsync($"/api/v1/users/{user.Id}", new { displayName = "Leaver", email = (string?)null, roles = new[] { "Reader" }, isActive = false });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await session.Client.GetAsync("/api/v1/me")).StatusCode);
    }

    [Fact]
    public async Task The_last_active_administrator_cannot_be_demoted_or_deactivated()
    {
        var fresh = factory.With();
        var admin = await ApiSession.AdminAsync(fresh);
        var me = await admin.Client.GetFromJsonAsync<MeResponse>("/api/v1/me");

        var demote = await admin.Client.PutAsJsonAsync($"/api/v1/users/{me!.Id}", new { displayName = "Administrator", email = (string?)null, roles = new[] { "Editor" }, isActive = true });
        var deactivate = await admin.Client.PutAsJsonAsync($"/api/v1/users/{me.Id}", new { displayName = "Administrator", email = (string?)null, roles = new[] { "Administrator" }, isActive = false });

        Assert.Equal(HttpStatusCode.Conflict, demote.StatusCode);
        Assert.Equal(UserAdministration.LastAdministratorMessage, (await demote.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
        Assert.Equal(HttpStatusCode.Conflict, deactivate.StatusCode);

        await fresh.CreateUserAsync("second-admin", Roles.Administrator);
        var allowed = await admin.Client.PutAsJsonAsync($"/api/v1/users/{me.Id}", new { displayName = "Administrator", email = (string?)null, roles = new[] { "Editor" }, isActive = true });
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

    [Fact]
    public async Task Two_administrators_demoting_each_other_at_once_leave_one_administrator()
    {
        var fresh = factory.With();
        var second = await fresh.CreateUserAsync("second-admin", Roles.Administrator);
        var firstSession = await ApiSession.AdminAsync(fresh);
        var secondSession = await ApiSession.SignInAsync(fresh, "second-admin", VitalsApiFactory.UserPassword);
        var first = await firstSession.Client.GetFromJsonAsync<MeResponse>("/api/v1/me");
        var stampBefore = await AdministratorRoleStampAsync(fresh);

        var responses = await Task.WhenAll(
            Task.Run(() => firstSession.Client.PutAsJsonAsync($"/api/v1/users/{second.Id}", new { displayName = "Second", email = (string?)null, roles = new[] { "Editor" }, isActive = true })),
            Task.Run(() => secondSession.Client.PutAsJsonAsync($"/api/v1/users/{first!.Id}", new { displayName = "Administrator", email = (string?)null, roles = new[] { "Editor" }, isActive = true })));

        // The loser is refused by the rule (409), or by its own demotion if that landed before its request began (403).
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, r => r.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.Forbidden);
        using var scope = fresh.Services.CreateScope();
        var administrators = await scope.ServiceProvider.GetRequiredService<UserManager<VitalsUser>>().GetUsersInRoleAsync(Roles.Administrator);
        Assert.Single(administrators, u => u.IsActive);

        // Each update first writes the Administrator role row. That write is what makes updates wait for each other on
        // SQL Server; SQLite already lets only one writer through at a time.
        Assert.NotEqual(stampBefore, await AdministratorRoleStampAsync(fresh));
    }

    [Fact]
    public async Task Resetting_a_password_signs_the_user_out_and_clears_a_lockout()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("forgetful"), Roles.Reader);
        var session = await ApiSession.SignInAsync(factory, user.UserName!, VitalsApiFactory.UserPassword);
        var other = await ApiSession.StartAsync(factory);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await other.LoginAsync(user.UserName!, "wrong-password");
        }

        var admin = await ApiSession.AdminAsync(factory);
        var response = await admin.Client.PostAsJsonAsync($"/api/v1/users/{user.Id}/reset-password", new { newPassword = "Brand-New-Pass2" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await session.Client.GetAsync("/api/v1/me")).StatusCode);
        Assert.Null((await admin.Client.GetFromJsonAsync<UserSummary>($"/api/v1/users/{user.Id}"))!.LockedOutUntil);
        Assert.Equal(HttpStatusCode.OK, (await other.LoginAsync(user.UserName!, "Brand-New-Pass2")).StatusCode);
    }

    [Theory]
    [InlineData("Abcdefg-123", false)]
    [InlineData("Abcdefgh-123", true)]
    public async Task A_password_needs_at_least_12_characters(string password, bool accepted)
    {
        var admin = await ApiSession.AdminAsync(factory);

        var response = await admin.Client.PostAsJsonAsync("/api/v1/users", new { userName = FactoryExtensions.NewUserName("len"), displayName = "Length", password, roles = new[] { "Reader" } });

        Assert.Equal(accepted ? HttpStatusCode.Created : HttpStatusCode.BadRequest, response.StatusCode);
        if (!accepted)
        {
            Assert.Contains("Passwords must be at least 12 characters.", (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!.Errors["password"]);
        }
    }

    [Fact]
    public async Task A_long_invalid_role_is_cut_short_in_the_message()
    {
        var admin = await ApiSession.AdminAsync(factory);

        var response = await admin.Client.PostAsJsonAsync("/api/v1/users", new { userName = FactoryExtensions.NewUserName("role"), displayName = "Role", password = VitalsApiFactory.UserPassword, roles = new[] { new string('x', 5000) } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var message = Assert.Single((await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!.Errors["roles[0]"]);
        Assert.Equal($"'{new string('x', 50)}…' is not a role. Choose Reader, Editor or Administrator.", message);
    }

    [Fact]
    public async Task A_weak_new_password_is_refused()
    {
        var user = await factory.CreateUserAsync(FactoryExtensions.NewUserName("weak"), Roles.Reader);
        var admin = await ApiSession.AdminAsync(factory);

        var response = await admin.Client.PostAsJsonAsync($"/api/v1/users/{user.Id}/reset-password", new { newPassword = "password" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Passwords must have at least one digit ('0'-'9').", (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!.Errors["newPassword"]);
    }

    [Fact]
    public async Task An_unknown_user_is_not_found()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var id = Guid.CreateVersion7();

        var get = await admin.Client.GetAsync($"/api/v1/users/{id}");
        var put = await admin.Client.PutAsJsonAsync($"/api/v1/users/{id}", new { displayName = "Nobody", email = (string?)null, roles = new[] { "Reader" }, isActive = true });
        var reset = await admin.Client.PostAsJsonAsync($"/api/v1/users/{id}/reset-password", new { newPassword = "Brand-New-Pass2" });

        foreach (var response in new[] { get, put, reset })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal(UserAdministration.NotFoundMessage, (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
        }
    }

    private static async Task<string?> AdministratorRoleStampAsync(WebApplicationFactory<Program> host)
    {
        using var scope = host.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>().FindByNameAsync(Roles.Administrator))!.ConcurrencyStamp;
    }
}
