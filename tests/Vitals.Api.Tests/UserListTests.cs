using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Tests.Support;
using Vitals.Api.Users;
using Vitals.Core;

namespace Vitals.Api.Tests;

/// <summary>The accounts register and an account's page (the admin screens spec, 3.2 and 3.5).</summary>
public class UserListTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task The_list_says_when_each_account_was_created_and_who_deactivated_it()
    {
        var fresh = factory.With();
        var admin = await ApiSession.AdminAsync(fresh);
        var me = await admin.Client.GetFromJsonAsync<MeResponse>("/api/v1/me");
        var created = await CreateAsync(admin, "apierce", "Alan Pierce", "alan.pierce@riverton.example", "Editor");
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.PutAsJsonAsync($"/api/v1/users/{created.Id}", new { displayName = "Alan Pierce", email = "alan.pierce@riverton.example", roles = new[] { "Reader", "Editor" }, isActive = false })).StatusCode);

        var list = await admin.Client.GetFromJsonAsync<UserListResponse>("/api/v1/users", VitalsJson.Options);

        var alan = Assert.Single(list!.Items, u => u.UserName == "apierce");
        Assert.Equal((me!.Id, "Administrator"), (alan.Created!.ById, alan.Created.ByName));
        Assert.Equal((me.Id, "Administrator"), (alan.Deactivated!.ById, alan.Deactivated.ByName));
        Assert.InRange(alan.Deactivated.At, alan.Created.At, DateTime.UtcNow.AddSeconds(1));
        Assert.Null(alan.LastSignInAt);
        var administrator = Assert.Single(list.Items, u => u.UserName == "admin");
        Assert.Null(administrator.Deactivated);
        Assert.Null(administrator.Created!.ById);
        Assert.NotNull(administrator.LastSignInAt);
    }

    [Fact]
    public async Task The_list_filters_by_text_role_status_and_email_and_counts_every_account()
    {
        var fresh = factory.With();
        var admin = await ApiSession.AdminAsync(fresh);
        await CreateAsync(admin, "dwhitfield", "Dana Whitfield", "Dana.Whitfield@riverton.example", "Reader", "Editor");
        await CreateAsync(admin, "rtanaka", "Rob Tanaka", null, "Reader", "Editor");
        await CreateAsync(admin, "gliu", "Grace Liu", "grace.liu@riverton.example", "Reader");
        var alan = await CreateAsync(admin, "apierce", "Alan Pierce", "alan.pierce@riverton.example", "Reader", "Editor");
        await admin.Client.PutAsJsonAsync($"/api/v1/users/{alan.Id}", new { displayName = "Alan Pierce", email = "alan.pierce@riverton.example", roles = new[] { "Reader", "Editor" }, isActive = false });
        var locked = await ApiSession.StartAsync(fresh);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await locked.LoginAsync("gliu", "wrong-password");
        }

        async Task<string[]> NamesAsync(string query) =>
            [.. (await admin.Client.GetFromJsonAsync<UserListResponse>($"/api/v1/users?{query}", VitalsJson.Options))!.Items.Select(u => u.UserName)];

        Assert.Equal(["admin", "apierce", "dwhitfield", "gliu", "rtanaka"], await NamesAsync(""));
        Assert.Equal(["dwhitfield"], await NamesAsync("q=WHITFIELD"));
        Assert.Equal(["dwhitfield"], await NamesAsync("q=dana.whit"));
        Assert.Equal(["rtanaka"], await NamesAsync("q=rtan"));
        Assert.Equal(["apierce", "dwhitfield", "rtanaka"], await NamesAsync("role=Editor"));
        Assert.Equal(["admin", "gliu"], await NamesAsync("role=reader&role=administrator"));
        Assert.Equal(["admin", "dwhitfield", "gliu", "rtanaka"], await NamesAsync("status=active"));
        Assert.Equal(["apierce"], await NamesAsync("status=deactivated"));
        Assert.Equal(["gliu"], await NamesAsync("status=lockedOut"));
        Assert.Equal(["admin", "rtanaka"], await NamesAsync("email=without"));
        Assert.Equal(["apierce", "dwhitfield", "gliu"], await NamesAsync("email=with"));
        Assert.Equal(["rtanaka"], await NamesAsync("role=Editor&email=without&status=active"));

        var filtered = await admin.Client.GetFromJsonAsync<UserListResponse>("/api/v1/users?q=nobody", VitalsJson.Options);
        Assert.Equal(0, filtered!.Total);
        Assert.Equal(new UserCounts(5, 4, 1, 1, 2, 1, 3, 1, 0), filtered.Counts);
    }

    [Theory]
    [InlineData("role=Owner", "role")]
    [InlineData("status=gone", "status")]
    [InlineData("email=maybe", "email")]
    [InlineData("microsoft=sometimes", "microsoft")]
    public async Task A_filter_outside_its_values_is_invalid(string query, string path)
    {
        var admin = await ApiSession.AdminAsync(factory);

        var response = await admin.Client.GetAsync($"/api/v1/users?{query}");

        Assert.Equal([path], (await response.ErrorsAsync()).Keys);
    }

    [Fact]
    public async Task A_text_filter_longer_than_100_characters_is_invalid()
    {
        var admin = await ApiSession.AdminAsync(factory);

        var response = await admin.Client.GetAsync($"/api/v1/users?q={new string('x', 101)}");

        Assert.Equal(["Use at most 100 characters."], (await response.ErrorsAsync())["q"]);
    }

    [Fact]
    public async Task An_account_page_names_the_records_with_its_email_and_how_its_password_was_set()
    {
        var fresh = factory.With();
        var templates = await fresh.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(fresh);
        var me = await admin.Client.GetFromJsonAsync<MeResponse>("/api/v1/me");
        var dana = await CreateAsync(admin, "dwhitfield", "Dana Whitfield", "Dana.Whitfield@riverton.example", "Reader", "Editor");
        var harbor = await SystemAsync(admin, templates.System, "Harbor HR", owner: "dana.whitfield@riverton.example");
        await SystemAsync(admin, templates.System, "Permit Portal", contact: ("Dana Whitfield", "DANA.WHITFIELD@riverton.example", true));
        await SystemAsync(admin, templates.System, "Vendor Desk", contact: ("Dana Whitfield", "dana.whitfield@riverton.example", false));
        var archived = await SystemAsync(admin, templates.System, "Retired HR", owner: "dana.whitfield@riverton.example");
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.DeleteAsync($"/api/v1/systems/{archived}")).StatusCode);

        var before = await admin.Client.GetFromJsonAsync<UserDetail>("/api/v1/users/by-name/DWHITFIELD", VitalsJson.Options);
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.PostAsJsonAsync($"/api/v1/users/{dana.Id}/reset-password", new { newPassword = "Brand-New-Pass2" })).StatusCode);
        var after = await admin.Client.GetFromJsonAsync<UserDetail>("/api/v1/users/by-name/dwhitfield", VitalsJson.Options);

        Assert.Equal(dana.Id, before!.User.Id);
        Assert.Equal((PasswordEvent.Created, me!.Id), (before.Password.Event, before.Password.ById));
        Assert.Equal((PasswordEvent.Reset, me.Id, "Administrator"), (after!.Password.Event, after.Password.ById, after.Password.ByName));
        Assert.Equal(
            [("Harbor HR", "owner"), ("Permit Portal", "internal")],
            after.Records.Select(r => (r.Name, string.Join(" ", r.Roles.Select(role => role.ToString().ToLowerInvariant())))));
        Assert.Equal(harbor, after.Records[0].Id);
    }

    [Fact]
    public async Task An_account_without_an_email_has_no_records_and_an_unknown_name_is_not_found()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var userName = FactoryExtensions.NewUserName("nomail");
        await factory.CreateUserAsync(userName, Roles.Reader);

        var detail = await admin.Client.GetFromJsonAsync<UserDetail>($"/api/v1/users/by-name/{userName}", VitalsJson.Options);
        var missing = await admin.Client.GetAsync("/api/v1/users/by-name/nobody-at-all");

        Assert.Empty(detail!.Records);
        Assert.Equal((PasswordEvent.Created, (Guid?)null), (detail.Password.Event, detail.Password.ById));
        Assert.Equal(UserAdministration.NotFoundMessage, await missing.ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Readers_and_editors_cannot_list_accounts()
    {
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);

        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.GetAsync("/api/v1/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.GetAsync("/api/v1/users/by-name/admin")).StatusCode);
    }

    private static async Task<CreatedUserResponse> CreateAsync(ApiSession admin, string userName, string displayName, string? email, params string[] roles)
    {
        var response = await admin.Client.PostAsJsonAsync("/api/v1/users", new { userName, displayName, email, password = VitalsApiFactory.UserPassword, roles });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CreatedUserResponse>())!;
    }

    private static async Task<Guid> SystemAsync(ApiSession session, Guid template, string name, string? owner = null, (string Name, string Email, bool Internal)? contact = null)
    {
        var body = RecordApi.NewSystem(template, name);
        body["ownerEmail"] = owner;
        body["values"] = new JsonObject
        {
            ["vendorName"] = "Northwind",
            ["supportContacts"] = contact is { } c
                ? new JsonArray(new JsonObject { ["id"] = Guid.NewGuid(), ["name"] = c.Name, ["email"] = c.Email, ["isInternal"] = c.Internal })
                : new JsonArray(),
        };
        var response = await session.Client.PostAsJsonAsync("/api/v1/systems", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.JsonAsync()).Id();
    }
}
