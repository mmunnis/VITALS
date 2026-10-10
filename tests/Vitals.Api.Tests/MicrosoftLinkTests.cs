using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests;

/// <summary>
/// The Microsoft link on the Users pages and the counts beside it (the SSO spec, 3.3 and 3.5): each account's link and
/// how it last signed in, the filter, unlinking (audited, nobody signed out), an account's link history, the Sign-in
/// page's status, the Administration overview's Sign-in row and Recent activity.
/// </summary>
public sealed class MicrosoftLinkTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private readonly FakeEntra _entra = new();

    private async Task<(WebApplicationFactory<Program> Host, ApiSession Admin, VitalsUser Dana, FakeIdentity Who)> LinkedDanaAsync()
    {
        var host = factory.WithEntra(_entra);
        var admin = await ApiSession.AdminAsync(host);
        await admin.UseMicrosoftAsync("hybrid");
        var dana = await host.CreateUserWithEmailAsync("dana.whitfield@riverton.example", Roles.Editor);
        var who = FakeIdentity.New("dana.whitfield@riverton.example");
        Assert.Equal("/", (await (await ApiSession.StartAsync(host)).MicrosoftSignInAsync(_entra, who)).Headers.Location!.OriginalString);
        return (host, admin, dana, who);
    }

    private static async Task<JsonObject> DetailAsync(ApiSession admin, VitalsUser user) =>
        (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/users/by-name/{user.UserName}"))!;

    [Fact]
    public async Task The_users_list_says_who_is_linked_and_how_each_last_signed_in()
    {
        var (host, admin, dana, who) = await LinkedDanaAsync();
        await host.CreateUserWithEmailAsync("grace.liu@riverton.example", Roles.Reader);

        var linked = await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/users?microsoft=linked");
        var notLinked = await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/users?microsoft=notLinked");

        var row = Assert.Single(linked!["items"]!.AsArray())!;
        Assert.Equal((dana.UserName, "dana.whitfield@riverton.example", who.ObjectId, "microsoft"), (row["userName"]!.GetValue<string>(), row["microsoft"]!["email"]!.GetValue<string>(), row["microsoft"]!["objectId"]!.GetValue<string>(), row["lastSignInWith"]!.GetValue<string>()));
        Assert.NotNull(row["microsoft"]!["linkedAt"]);
        Assert.Equal(2, notLinked!["total"]!.GetValue<int>());
        Assert.Equal(("hybrid", 1), (linked["signInMode"]!.GetValue<string>(), linked["counts"]!["linked"]!.GetValue<int>()));
        Assert.Equal("password", notLinked["items"]!.AsArray().Single(u => u!["userName"]!.GetValue<string>() == "admin")!["lastSignInWith"]!.GetValue<string>());
    }

    [Fact]
    public async Task Unlinking_is_audited_keeps_the_person_signed_in_and_links_again_at_the_next_sign_in()
    {
        var (host, admin, dana, _) = await LinkedDanaAsync();
        var danasSession = await ApiSession.StartAsync(host);
        await danasSession.MicrosoftSignInAsync(_entra, FakeIdentity.New("dana.whitfield@riverton.example") with { ObjectId = (await DetailAsync(admin, dana))["user"]!["microsoft"]!["objectId"]!.GetValue<string>() });

        var unlinked = await admin.Client.DeleteAsync($"/api/v1/users/{dana.Id}/microsoft-link");
        var again = await admin.Client.DeleteAsync($"/api/v1/users/{dana.Id}/microsoft-link");
        var stillIn = await danasSession.Client.GetAsync("/api/v1/me");
        var replacement = FakeIdentity.New("dana.whitfield@riverton.example");
        var relinked = await (await ApiSession.StartAsync(host)).MicrosoftSignInAsync(_entra, replacement);

        Assert.Equal(HttpStatusCode.OK, unlinked.StatusCode);
        var summary = await unlinked.JsonAsync();
        Assert.Null(summary["microsoft"]);
        Assert.Equal("Administrator", summary["unlinked"]!["byName"]!.GetValue<string>());
        Assert.Equal($"{dana.DisplayName}’s account isn’t linked to Microsoft.", await again.ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal(HttpStatusCode.OK, stillIn.StatusCode);
        Assert.Equal("/", relinked.Headers.Location!.OriginalString);
        Assert.Equal(replacement.ObjectId, (await DetailAsync(admin, dana))["user"]!["microsoft"]!["objectId"]!.GetValue<string>());
        await using var scope = host.Services.CreateAsyncScope();
        var unlink = await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().AuditEvents.AsNoTracking().SingleAsync(e => e.Action == AuditAction.Unlink);
        Assert.Equal((AuditEntityTypes.User, dana.Id.ToString(), "Administrator"), (unlink.EntityType, unlink.EntityId, unlink.UserName));
        Assert.Contains("dana.whitfield@riverton.example", unlink.Changes, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Only_administrators_unlink_and_an_unknown_account_is_not_found()
    {
        var (host, admin, dana, _) = await LinkedDanaAsync();
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);

        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.DeleteAsync($"/api/v1/users/{dana.Id}/microsoft-link")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.Client.DeleteAsync($"/api/v1/users/{Guid.CreateVersion7()}/microsoft-link")).StatusCode);
    }

    [Fact]
    public async Task An_accounts_page_has_its_link_history_newest_first()
    {
        var (host, admin, dana, who) = await LinkedDanaAsync();
        var other = FakeIdentity.New("dana.whitfield@riverton.example");
        await (await ApiSession.StartAsync(host)).MicrosoftSignInAsync(_entra, other);
        await admin.Client.DeleteAsync($"/api/v1/users/{dana.Id}/microsoft-link");

        var detail = await DetailAsync(admin, dana);

        var microsoft = detail["microsoft"]!;
        Assert.Equal(("hybrid", "Riverton County"), (microsoft["mode"]!.GetValue<string>(), microsoft["tenantName"]!.GetValue<string>()));
        Assert.NotNull(microsoft["lastSignInAt"]);
        var history = microsoft["history"]!.AsArray();
        Assert.Equal(["unlinked", "refused", "linked"], history.Select(h => h!["kind"]!.GetValue<string>()));
        Assert.Equal(("linkedElsewhere", other.ObjectId, who.ObjectId, (Guid?)null), (history[1]!["reason"]!.GetValue<string>(), history[1]!["objectId"]!.GetValue<string>(), history[1]!["linkedObjectId"]!.GetValue<string>(), history[1]!["byId"]?.GetValue<Guid>()));
        Assert.Equal((dana.Id, "dana.whitfield@riverton.example"), (history[2]!["byId"]!.GetValue<Guid>(), history[2]!["email"]!.GetValue<string>()));
        Assert.Null(history[2]!["reason"]);
    }

    [Fact]
    public async Task The_sign_in_page_counts_links_the_last_microsoft_sign_in_and_refusals()
    {
        var (host, admin, dana, _) = await LinkedDanaAsync();
        await host.CreateUserWithEmailAsync("grace.liu@riverton.example", Roles.Reader);
        await (await ApiSession.StartAsync(host)).MicrosoftSignInAsync(_entra, FakeIdentity.New("jamie.ortiz@riverton.example"));
        await (await ApiSession.StartAsync(host)).MicrosoftSignInAsync(_entra, FakeIdentity.New("nobody@riverton.example"));

        var status = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/settings/sign-in"))!["status"]!;

        var accounts = status["accounts"]!.AsArray();
        Assert.Equal(3, accounts.Count);
        var danaRow = accounts.Single(a => a!["id"]!.GetValue<Guid>() == dana.Id)!;
        Assert.Equal(("Editor", true, true), (danaRow["role"]!.GetValue<string>(), danaRow["linked"]!.GetValue<bool>(), danaRow["hasEmail"]!.GetValue<bool>()));
        Assert.Equal((false, false), (accounts.Single(a => a!["userName"]!.GetValue<string>() == "admin")!["linked"]!.GetValue<bool>(), accounts.Single(a => a!["userName"]!.GetValue<string>() == "admin")!["hasEmail"]!.GetValue<bool>()));
        Assert.Equal(dana.DisplayName, status["lastMicrosoftSignIn"]!["displayName"]!.GetValue<string>());
        Assert.Equal(2, status["refusedLast7Days"]!.GetValue<int>());
        Assert.Equal(("noAccount", 2), (status["refusals"]![0]!["reason"]!.GetValue<string>(), status["refusals"]![0]!["count"]!.GetValue<int>()));
        Assert.Null(status["lastPasswordSignIn"]);
    }

    [Fact]
    public async Task The_overview_has_a_sign_in_row()
    {
        var (_, admin, dana, _) = await LinkedDanaAsync();

        var row = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/admin/overview"))!["signIn"]!;

        Assert.Equal(("hybrid", 2, 1, dana.DisplayName), (row["mode"]!.GetValue<string>(), row["active"]!.GetValue<int>(), row["linked"]!.GetValue<int>(), row["lastMicrosoftSignIn"]!["displayName"]!.GetValue<string>()));
        Assert.Equal(("Sign-in mode set to Hybrid", "Administrator"), (row["lastChange"]!["what"]!.GetValue<string>(), row["lastChange"]!["byName"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Recent_activity_says_who_linked_and_who_unlinked()
    {
        var (_, admin, dana, _) = await LinkedDanaAsync();
        await admin.Client.DeleteAsync($"/api/v1/users/{dana.Id}/microsoft-link");
        var adminId = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/me"))!["id"]!.GetValue<Guid>();

        var danas = await admin.Client.GetFromJsonAsync<JsonArray>($"/api/v1/users/{dana.Id}/activity");
        var admins = await admin.Client.GetFromJsonAsync<JsonArray>($"/api/v1/users/{adminId}/activity");

        var link = Assert.Single(danas!)!;
        Assert.Equal(("link", "User", dana.DisplayName, "dana.whitfield@riverton.example"), (link["action"]!.GetValue<string>(), link["entityType"]!.GetValue<string>(), link["subject"]!.GetValue<string>(), link["detail"]!.GetValue<string>()));
        Assert.Equal(("unlink", dana.DisplayName), (admins![0]!["action"]!.GetValue<string>(), admins[0]!["subject"]!.GetValue<string>()));
        Assert.Equal(("Setting", "Sign-in settings"), (admins[1]!["entityType"]!.GetValue<string>(), admins[1]!["subject"]!.GetValue<string>()));
    }
}
