using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests;

/// <summary>
/// The Audit log (the audit history spec, 3.2 and 3.5; choices 11 and 12): every event grouped by save, newest first, a
/// page at a time; the area, action, person, date and text filters; what each save was about by name, and the fields it
/// changed by their labels from the template version in force.
/// </summary>
public class AuditLogTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private static readonly DateTime Start = new(2020, 3, 2, 9, 0, 0, DateTimeKind.Utc);

    private async Task AddAsync(params AuditEventEntity[] events)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
        db.AuditEvents.AddRange(events);
        await db.SaveChangesAsync();
    }

    private static AuditEventEntity Event(DateTime at, Guid? userId, string entityType, AuditAction action, string changes = "{}", string userName = "Dana Whitfield", string? entityId = null, Guid? recordId = null) => new()
    {
        At = at,
        UserId = userId,
        UserName = userName,
        EntityType = entityType,
        EntityId = entityId ?? Guid.NewGuid().ToString(),
        RecordId = recordId,
        Action = action,
        Changes = changes,
    };

    private static async Task<JsonObject> SavesAsync(ApiSession admin, string query) =>
        (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit/saves?{query}"))!;

    private static IEnumerable<string> Actions(JsonNode save) => save["events"]!.AsArray().Select(e => e!["action"]!.GetValue<string>());

    [Fact]
    public async Task The_events_of_one_save_are_one_entry_with_the_records_own_event_first()
    {
        var dana = Guid.NewGuid();
        var record = Guid.NewGuid();
        await AddAsync(
            Event(Start, dana, AuditEntityTypes.Attachment, AuditAction.Create, """{"fileName":{"new":"runbook.pdf"}}""", recordId: record),
            Event(Start, dana, AuditEntityTypes.System, AuditAction.Update, """{"name":{"old":"Harbor","new":"Harbor HR"}}""", entityId: record.ToString(), recordId: record),
            Event(Start.AddMinutes(5), dana, AuditEntityTypes.Review, AuditAction.Review, recordId: record));
        var admin = await ApiSession.AdminAsync(factory);

        var page = await SavesAsync(admin, $"userId={dana}");

        var saves = page["saves"]!.AsArray();
        Assert.Equal([["review"], ["update", "create"]], saves.Select(s => Actions(s!).ToArray()));
        Assert.Equal((Start, dana, "Dana Whitfield"), (saves[1]!["at"]!.GetValue<DateTime>(), saves[1]!["userId"]!.GetValue<Guid>(), saves[1]!["userName"]!.GetValue<string>()));
        Assert.Equal(("Harbor HR", "records"), (saves[1]!["events"]![0]!["what"]!.GetValue<string>(), saves[1]!["events"]![0]!["area"]!.GetValue<string>()));
        Assert.Equal("runbook.pdf", saves[1]!["events"]![1]!["what"]!.GetValue<string>());
        Assert.Equal((2, 3), (page["matching"]!.GetValue<int>(), page["events"]!.GetValue<int>()));
        Assert.Null(page["next"]);
    }

    [Fact]
    public async Task Show_more_pages_back_by_save_and_keeps_a_moment_two_saves_share_on_one_page()
    {
        var who = Guid.NewGuid();
        await AddAsync(
            Event(Start.AddMinutes(5), who, AuditEntityTypes.Setting, AuditAction.Update, userName: "A"),
            Event(Start.AddMinutes(4), who, AuditEntityTypes.Setting, AuditAction.Update, userName: "A"),
            Event(Start.AddMinutes(4), who, AuditEntityTypes.Setting, AuditAction.Update, userName: "B"),
            Event(Start.AddMinutes(3), who, AuditEntityTypes.Setting, AuditAction.Update, userName: "A"),
            Event(Start.AddMinutes(2), who, AuditEntityTypes.Setting, AuditAction.Update, userName: "A"));
        var admin = await ApiSession.AdminAsync(factory);

        var first = await SavesAsync(admin, $"userId={who}&take=2");
        var second = await SavesAsync(admin, $"userId={who}&take=2&before={first["next"]!.GetValue<DateTime>():O}");

        Assert.Equal([Start.AddMinutes(5), Start.AddMinutes(4), Start.AddMinutes(4)], first["saves"]!.AsArray().Select(s => s!["at"]!.GetValue<DateTime>()));
        Assert.Equal(Start.AddMinutes(4), first["next"]!.GetValue<DateTime>());
        Assert.Equal([Start.AddMinutes(3), Start.AddMinutes(2)], second["saves"]!.AsArray().Select(s => s!["at"]!.GetValue<DateTime>()));
        Assert.Null(second["next"]);
        Assert.Equal(5, first["matching"]!.GetValue<int>());
    }

    [Fact]
    public async Task An_accounts_roles_saved_just_after_it_join_its_save()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var by = Guid.NewGuid();
        var account = Guid.NewGuid();
        await AddAsync(
            Event(Start, by, AuditEntityTypes.User, AuditAction.Update, """{"displayName":{"old":"Grace","new":"Grace Liu"}}""", "Sam Whitaker", account.ToString()),
            Event(Start.AddSeconds(1), by, AuditEntityTypes.UserRole, AuditAction.Delete, """{"role":{"old":"Reader"}}""", "Sam Whitaker", $"{account}/{Guid.NewGuid()}"),
            Event(Start.AddSeconds(1), by, AuditEntityTypes.UserRole, AuditAction.Create, """{"role":{"new":"Editor"}}""", "Sam Whitaker", $"{account}/{Guid.NewGuid()}"));

        var saves = (await SavesAsync(admin, $"userId={by}"))["saves"]!.AsArray();

        var save = Assert.Single(saves)!;
        Assert.Equal(["update", "create", "delete"], [Actions(save).First(), .. Actions(save).Skip(1).Order(StringComparer.Ordinal)]);
        Assert.Equal(Start, save["at"]!.GetValue<DateTime>());
        Assert.All(save["events"]!.AsArray(), e => Assert.Equal("users", e!["area"]!.GetValue<string>()));
        Assert.Equal("Grace Liu", save["events"]![0]!["what"]!.GetValue<string>());
    }

    [Fact]
    public async Task The_area_action_and_person_filters_narrow_the_log()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var day = Start.AddDays(40);
        var marker = Guid.NewGuid();
        await AddAsync(
            Event(day, null, AuditEntityTypes.SignIn, AuditAction.WrongPassword, $$"""{"with":"password","typed":"js","length":6,"marker":"{{marker}}"}""", "No account", "js••••"),
            Event(day.AddMinutes(1), null, AuditEntityTypes.AuditLog, AuditAction.Prune, $$"""{"removed":4,"marker":"{{marker}}"}""", "System", "sign-in-activity"),
            Event(day.AddMinutes(2), null, AuditEntityTypes.Setting, AuditAction.Update, $$"""{"marker":"{{marker}}"}""", "System", "OrganizationName"),
            Event(day.AddMinutes(3), null, AuditEntityTypes.System, AuditAction.Archive, $$"""{"marker":"{{marker}}"}""", "System"),
            Event(day.AddMinutes(4), null, AuditEntityTypes.System, AuditAction.Restore, $$"""{"marker":"{{marker}}"}""", "System"));
        var range = $"from={day:O}&to={day.AddMinutes(5):O}";

        async Task<IEnumerable<string>> ActionsAsync(string query) =>
            (await SavesAsync(admin, $"{range}&{query}"))["saves"]!.AsArray().SelectMany(s => Actions(s!));

        Assert.Equal(["prune", "wrongPassword"], await ActionsAsync("area=signIn"));
        Assert.Equal(["restore", "archive"], await ActionsAsync("action=archive,restore"));
        Assert.Equal(["restore", "archive"], await ActionsAsync("action=archive&action=restore"));
        Assert.Equal(["wrongPassword"], await ActionsAsync("who=noAccount"));
        Assert.Equal(["restore", "archive", "update", "prune"], await ActionsAsync("who=automatic"));
        Assert.Equal(["update"], await ActionsAsync("area=settings&who=automatic"));
        var unknown = (await SavesAsync(admin, $"{range}&area=signIn&action=wrongPassword"))["saves"]![0]!["events"]![0]!;
        Assert.Equal("js•••• (6 characters)", unknown["what"]!.GetValue<string>());
    }

    [Fact]
    public async Task The_text_matches_names_of_what_changed_and_sign_in_names()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var name = RecordApi.UniqueName("Quokka");
        var system = await editor.CreateSystemAsync(templates.System, name);
        var admin = await (await ApiSession.AdminAsync(factory)).Client.GetFromJsonAsync<JsonObject>("/api/v1/me");
        var session = await ApiSession.AdminAsync(factory);
        var marker = $"quokka-{Guid.NewGuid():N}"[..20];
        await AddAsync(
            Event(Start.AddDays(50), null, AuditEntityTypes.SignIn, AuditAction.SignInRefused, $$"""{"with":"microsoft","reason":"noAccount","email":"{{marker}}@riverton.example"}""", "Microsoft sign-in"),
            Event(Start.AddDays(51), admin!.Id(), AuditEntityTypes.Setting, AuditAction.Update, """{"value":{"old":"365","new":"180"}}""", "Administrator", "DefaultReviewCycleDays"));

        var byRecord = await SavesAsync(session, $"q={name.ToUpperInvariant()}&area=records");
        var byEmail = await SavesAsync(session, $"q={marker}");
        var bySetting = await SavesAsync(session, "q=default%20review&take=1");

        var created = Assert.Single(byRecord["saves"]!.AsArray())!;
        Assert.Equal((system.Id().ToString(), name), (created["events"]![0]!["entityId"]!.GetValue<string>(), created["events"]![0]!["what"]!.GetValue<string>()));
        Assert.Equal(["signInRefused"], byEmail["saves"]!.AsArray().SelectMany(s => Actions(s!)));
        Assert.Equal(("DefaultReviewCycleDays", "Default review cycle"), (bySetting["saves"]![0]!["events"]![0]!["entityId"]!.GetValue<string>(), bySetting["saves"]![0]!["events"]![0]!["what"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Fields_are_labelled_from_the_template_version_in_force_when_they_were_saved()
    {
        await factory.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(factory);
        var template = await (await admin.Client.PostAsJsonAsync("/api/v1/templates", new
        {
            name = RecordApi.UniqueName("Labelled"),
            appliesTo = "system",
            sections = new[] { new { key = "build", title = "Build", order = 40 } },
            fields = new[] { new { key = "code", section = "build", label = "Code", type = "text", order = 10 } },
        })).JsonAsync();
        var editor = await factory.CreateUserAsync(FactoryExtensions.NewUserName("labels"), Roles.Editor);
        var session = await ApiSession.SignInAsync(factory, editor.UserName!, VitalsApiFactory.UserPassword);
        var body = RecordApi.NewSystem(template.Id());
        body["values"] = new JsonObject { ["code"] = "A-1" };
        var system = await (await session.Client.PostAsJsonAsync("/api/v1/systems", body)).JsonAsync();
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.PutAsJsonAsync($"/api/v1/templates/{template.Id()}", new
        {
            expectedVersion = 1,
            sections = new[] { new { key = "build", title = "Build", order = 40 } },
            fields = new object[]
            {
                new { key = "code", section = "build", label = "Build code", type = "text", order = 10 },
                new { key = "notes", section = "build", label = "Build notes", type = "richText", order = 20 },
            },
        })).StatusCode);
        var update = RecordApi.UpdateOf(system);
        update["values"] = new JsonObject { ["code"] = "A-2" };
        var updated = await (await session.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", update)).JsonAsync();
        var upgraded = (await (await session.Client.PostAsJsonAsync($"/api/v1/records/{system.Id()}/upgrade-template", new { concurrencyStamp = updated.Stamp() })).JsonAsync())["record"]!;
        update = RecordApi.UpdateOf(upgraded.AsObject());
        update["values"] = new JsonObject { ["code"] = "A-3", ["notes"] = "<p>Built.</p>" };
        Assert.Equal(HttpStatusCode.OK, (await session.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", update)).StatusCode);

        var saves = (await SavesAsync(admin, $"userId={editor.Id}&area=records"))["saves"]!.AsArray().Select(s => s!["events"]![0]!).ToList();

        Assert.Equal(["update", "upgradeTemplate", "update", "create"], saves.Select(e => e["action"]!.GetValue<string>()));
        Assert.Equal(["Build code", "Build notes"], saves[0]["fields"]!.AsArray().Select(f => f!["label"]!.GetValue<string>()));
        Assert.Equal(("Build", "richText"), (saves[0]["fields"]![1]!["section"]!.GetValue<string>(), saves[0]["fields"]![1]!["type"]!.GetValue<string>()));
        Assert.Equal((2, (int?)1), (saves[1]["template"]!["version"]!.GetValue<int>(), saves[1]["template"]!["fromVersion"]?.GetValue<int>()));
        Assert.Equal(["Code"], saves[2]["fields"]!.AsArray().Select(f => f!["label"]!.GetValue<string>()));
        Assert.Equal((1, (int?)null), (saves[2]["template"]!["version"]!.GetValue<int>(), saves[2]["template"]!["fromVersion"]?.GetValue<int>()));
        Assert.Contains("Code", saves[3]["fields"]!.AsArray().Select(f => f!["label"]!.GetValue<string>()));
        Assert.Equal(template["name"]!.GetValue<string>(), saves[3]["template"]!["name"]!.GetValue<string>());
    }

    [Fact]
    public async Task Links_knowledge_entries_and_secrets_are_named()
    {
        var templates = await factory.ReferenceDataAsync();
        var editor = await factory.CreateUserAsync(FactoryExtensions.NewUserName("names"), Roles.Editor);
        var session = await ApiSession.SignInAsync(factory, editor.UserName!, VitalsApiFactory.UserPassword);
        var harbor = await session.CreateSystemAsync(templates.System, "Harbor HR");
        var kiosk = await session.CreateSystemAsync(templates.System, "Timekeeping Kiosk");
        await session.Client.PostAsJsonAsync($"/api/v1/records/{kiosk.Id()}/links", new { toRecordId = harbor.Id(), linkTypeCode = "depends-on" });
        await session.Client.PostAsJsonAsync($"/api/v1/records/{harbor.Id()}/knowledge-entries", new { title = "Payroll file rejected", solution = "<p>Resend.</p>" });
        var admin = await ApiSession.AdminAsync(factory);

        var page = await SavesAsync(admin, $"userId={editor.Id}&area=records");

        var whats = page["saves"]!.AsArray().Select(s => s!["events"]![0]!["what"]!.GetValue<string>()).ToList();
        Assert.Matches("^KB-[0-9]{4} Payroll file rejected$", whats[0]);
        Assert.Equal(["Timekeeping Kiosk depends on Harbor HR", "Timekeeping Kiosk", "Harbor HR"], whats.Skip(1));
        Assert.Equal(["Harbor HR", "Timekeeping Kiosk"], page["records"]!.AsArray().Select(r => r!["name"]!.GetValue<string>()).Order(StringComparer.Ordinal));
        var account = Assert.Single(page["accounts"]!.AsArray())!;
        Assert.Equal((editor.UserName, "Editor"), (account["userName"]!.GetValue<string>(), account["role"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Only_administrators_read_the_saves_and_bad_filters_are_refused()
    {
        var editor = await ApiSession.WithRoleAsync(factory, Roles.Editor);
        var admin = await ApiSession.AdminAsync(factory);

        var forbidden = await editor.Client.GetAsync("/api/v1/audit/saves");
        var errors = await (await admin.Client.GetAsync("/api/v1/audit/saves?area=widgets&action=peek&who=someone&take=0&from=2026-10-04T00:00:00Z&to=2026-10-03T00:00:00Z")).ErrorsAsync();
        var flat = await (await admin.Client.GetAsync("/api/v1/audit?area=widgets")).ErrorsAsync();

        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(["action", "area", "to", "who"], errors.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("Use one of: records, templates, users, lookups, settings, signIn, exports.", errors["area"].Single());
        Assert.Equal(["area"], flat.Keys);
    }

    [Fact]
    public async Task The_flat_log_takes_the_area_and_the_text_too()
    {
        var admin = await ApiSession.AdminAsync(factory);
        var marker = $"wombat-{Guid.NewGuid():N}"[..20];
        await AddAsync(Event(Start.AddDays(60), null, AuditEntityTypes.SignIn, AuditAction.SignInRefused, $$"""{"with":"microsoft","reason":"noAccount","email":"{{marker}}@riverton.example"}""", "Microsoft sign-in"));

        var found = (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?area=signIn&q={marker}"))!;

        Assert.Equal(1, found["total"]!.GetValue<int>());
    }
}
