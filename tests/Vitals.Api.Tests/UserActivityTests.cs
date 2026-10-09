using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Tests.Support;
using Vitals.Core;
using Vitals.Data.Entities;
using Vitals.Data.Records;

namespace Vitals.Api.Tests;

/// <summary>An account's recent activity and the email address its records suggest (the admin screens spec, 3.2, 3.5 and 3.7).</summary>
public class UserActivityTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task Recent_activity_lists_a_persons_changes_newest_first_with_what_they_were_about()
    {
        var fresh = factory.With();
        var templates = await fresh.ReferenceDataAsync();
        var editorUser = await fresh.CreateUserAsync("dwhitfield", Roles.Editor);
        var editor = await ApiSession.SignInAsync(fresh, "dwhitfield", VitalsApiFactory.UserPassword);
        var harbor = await editor.CreateSystemAsync(templates.System, "Harbor HR");
        var update = RecordApi.UpdateOf(harbor);
        update["shortDescription"] = "Cloud HR and payroll.";
        Assert.Equal(HttpStatusCode.OK, (await editor.Client.PutAsJsonAsync($"/api/v1/systems/{harbor.Id()}", update)).StatusCode);
        var entry = await (await editor.Client.PostAsJsonAsync($"/api/v1/records/{harbor.Id()}/knowledge-entries", new { title = "Payroll export fails", solution = "<p>Restart it.</p>" })).JsonAsync();
        Assert.Equal(HttpStatusCode.Created, (await editor.Client.PostAsJsonAsync($"/api/v1/records/{harbor.Id()}/reviews", new { note = "Checked." })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await editor.Client.PostAsJsonAsync($"/api/v1/records/{harbor.Id()}/export", new { format = "md", includeAttachments = false })).StatusCode);
        var admin = await ApiSession.AdminAsync(fresh);

        var activity = (await admin.Client.GetFromJsonAsync<List<UserActivityResponse>>($"/api/v1/users/{editorUser.Id}/activity", VitalsJson.Options))!;

        Assert.Equal(
            [
                (AuditAction.Export, "System", "Harbor HR", null, "Markdown"),
                (AuditAction.Review, "System", "Harbor HR", null, "Checked."),
                (AuditAction.Create, "KnowledgeEntry", "Harbor HR", "KB-0001 Payroll export fails", null),
                (AuditAction.Update, "System", "Harbor HR", null, "Identity"),
                (AuditAction.Create, "System", "Harbor HR", (string?)null, (string?)null),
            ],
            activity.Select(a => (a.Action, a.EntityType, a.Record?.Name, a.Subject, a.Detail)));
        Assert.Equal((harbor.Id(), RecordKind.System, harbor.Id()), (activity[0].Record!.Id, activity[0].Record!.Kind, activity[0].Record!.SystemId));
        Assert.Equal(entry.Id().ToString(), activity[2].SubjectKey);
    }

    [Fact]
    public async Task An_administrators_activity_names_the_accounts_settings_and_lists_they_changed()
    {
        var fresh = factory.With();
        await fresh.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(fresh);
        var me = await admin.Client.GetFromJsonAsync<MeResponse>("/api/v1/me");
        Assert.Equal(HttpStatusCode.Created, (await admin.Client.PostAsJsonAsync("/api/v1/users", new { userName = "gliu", displayName = "Grace Liu", roles = new[] { "Reader" } })).StatusCode);
        var settings = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/settings"))!;
        settings["defaultReviewCycleDays"] = 180;
        settings["expectedVersion"] = settings["version"]!.GetValue<long>();
        settings.Remove("version");
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.PutAsJsonAsync("/api/v1/settings", settings)).StatusCode);
        var types = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/lookups/SystemType"))!;
        var values = types["values"]!.AsArray();
        values[0]!["label"] = "Bought in";
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.PutAsJsonAsync("/api/v1/lookups/SystemType", new { values, expectedVersion = types["version"]!.GetValue<long>() })).StatusCode);

        var activity = (await admin.Client.GetFromJsonAsync<List<UserActivityResponse>>($"/api/v1/users/{me!.Id}/activity?take=3", VitalsJson.Options))!;

        Assert.Equal(
            [
                (AuditAction.Update, "LookupValue", "System types", "SystemType", (string?)null),
                (AuditAction.Create, "Setting", "Default review cycle and Reminder windows", "DefaultReviewCycleDays", "180 days"),
                (AuditAction.Create, "User", "Grace Liu", "gliu", "Reader"),
            ],
            activity.Select(a => (a.Action, a.EntityType, a.Subject, a.SubjectKey, a.Detail)));
        Assert.All(activity, a => Assert.Null(a.Record));
    }

    [Theory]
    [InlineData("take=0")]
    [InlineData("take=101")]
    public async Task Activity_takes_1_to_100_changes(string query)
    {
        var admin = await ApiSession.AdminAsync(factory);
        var me = await admin.Client.GetFromJsonAsync<MeResponse>("/api/v1/me");

        var response = await admin.Client.GetAsync($"/api/v1/users/{me!.Id}/activity?{query}");

        Assert.Equal(["take"], (await response.ErrorsAsync()).Keys);
    }

    [Fact]
    public async Task An_account_without_an_email_is_offered_the_address_its_records_use_for_that_name()
    {
        var fresh = factory.With();
        var templates = await fresh.ReferenceDataAsync();
        var rob = await fresh.CreateUserAsync("rtanaka", Roles.Editor);
        var admin = await ApiSession.AdminAsync(fresh);
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.PutAsJsonAsync($"/api/v1/users/{rob.Id}", new { displayName = "Rob Tanaka", email = (string?)null, roles = new[] { "Editor" }, isActive = true })).StatusCode);
        var fleetwise = await SystemAsync(admin, templates.System, "Fleetwise Maintenance", owner: ("rob tanaka", "Rob.Tanaka@riverton.example"));
        await SystemAsync(admin, templates.System, "Vendor Desk", contact: ("Rob Tanaka", "rob@vendor.example", false));
        await SystemAsync(admin, templates.System, "Other Rob", owner: ("Rob Tanakas", "other@riverton.example"));

        var suggested = await admin.Client.GetFromJsonAsync<SuggestedEmailResponse>($"/api/v1/users/{rob.Id}/suggested-email", VitalsJson.Options);

        Assert.Equal("rob.tanaka@riverton.example", suggested!.Email);
        var record = Assert.Single(suggested.Records);
        Assert.Equal((fleetwise, "Fleetwise Maintenance", RecordContactRole.Owner), (record.Id, record.Name, record.Role));
    }

    [Fact]
    public async Task Names_match_whatever_their_capitals_beyond_ascii()
    {
        var fresh = factory.With();
        var templates = await fresh.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(fresh);
        var emile = await (await admin.Client.PostAsJsonAsync("/api/v1/users", new { userName = "ezola", displayName = "Émile Zola", roles = new[] { "Reader" } })).JsonAsync();
        await SystemAsync(admin, templates.System, "Archives Portal", owner: ("ÉMILE ZOLA", "emile.zola@riverton.example"));

        var suggested = await admin.Client.GetFromJsonAsync<SuggestedEmailResponse>($"/api/v1/users/{emile.Id()}/suggested-email", VitalsJson.Options);

        Assert.Equal("emile.zola@riverton.example", suggested!.Email);
    }

    [Fact]
    public async Task No_address_is_offered_when_another_account_has_it_or_the_account_has_one()
    {
        var fresh = factory.With();
        var templates = await fresh.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(fresh);
        var rob = await (await admin.Client.PostAsJsonAsync("/api/v1/users", new { userName = "rtanaka", displayName = "Rob Tanaka", roles = new[] { "Editor" } })).JsonAsync();
        var robert = await (await admin.Client.PostAsJsonAsync("/api/v1/users", new { userName = "rtanaka2", displayName = "Rob Tanaka", email = "rob.tanaka@riverton.example", roles = new[] { "Editor" } })).JsonAsync();
        await SystemAsync(admin, templates.System, "Fleetwise Maintenance", owner: ("Rob Tanaka", "rob.tanaka@riverton.example"));

        var taken = await admin.Client.GetFromJsonAsync<SuggestedEmailResponse>($"/api/v1/users/{rob.Id()}/suggested-email", VitalsJson.Options);
        var hasOne = await admin.Client.GetFromJsonAsync<SuggestedEmailResponse>($"/api/v1/users/{robert.Id()}/suggested-email", VitalsJson.Options);
        var missing = await admin.Client.GetAsync($"/api/v1/users/{Guid.CreateVersion7()}/suggested-email");

        Assert.Equal((null, 0), (taken!.Email, taken.Records.Count));
        Assert.Equal((null, 0), (hasOne!.Email, hasOne.Records.Count));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    private static async Task<Guid> SystemAsync(ApiSession session, Guid template, string name, (string Name, string Email)? owner = null, (string Name, string Email, bool Internal)? contact = null)
    {
        var body = RecordApi.NewSystem(template, name);
        body["ownerName"] = owner?.Name;
        body["ownerEmail"] = owner?.Email;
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
