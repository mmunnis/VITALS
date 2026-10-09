using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Endpoints;
using Vitals.Api.Tests.Support;
using Vitals.Data.Reminders;
using Vitals.Email.Tests.Support;

namespace Vitals.Api.Tests;

/// <summary>
/// The reminder endpoints (sub-project 5 spec 3 "5b", 4): the settings and the test email (Administrators), a record's
/// reminders (Readers), acknowledging (Editors), and the log (Administrators). Each test has a database of its own; email
/// only ever goes to a fake relay on this machine.
/// </summary>
public sealed class ReminderEndpointsTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>, IAsyncDisposable
{
    private const string RelayPassword = "relay-pass-1";

    private readonly FakeSmtpServer _relay = new();

    public ValueTask DisposeAsync() => _relay.DisposeAsync();

    private static string Day(int days) => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(days).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>A host whose reminders go through the fake relay (on unless said otherwise), and its Harbor HR (Dana, a renewal 12 days off) and Permit Portal (Jordan, 30).</summary>
    private async Task<(WebApplicationFactory<Program> Host, Guid Harbor, Guid Permit)> EstateAsync(params (string Key, string? Value)[] more)
    {
        var host = factory.With(
            [
                ("Reminders:Smtp:Host", "127.0.0.1"),
                ("Reminders:Smtp:Port", _relay.Port.ToString(CultureInfo.InvariantCulture)),
                ("Reminders:Smtp:Security", "None"),
                ("Reminders:SenderAddress", "vitals@riverton.example"),
                ("Reminders:PublicBaseUrl", "https://vitals.riverton.example"),
                .. more,
            ]);
        var templates = await host.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(host);
        var ids = new List<Guid>();
        foreach (var (name, owner, days) in new[] { ("Harbor HR", "dana.whitfield@riverton.example", 12), ("Permit Portal", "jordan.castillo@riverton.example", 30) })
        {
            var body = RecordApi.NewSystem(templates.System, name);
            body["ownerEmail"] = owner;
            body["values"] = new JsonObject { ["renewalDate"] = Day(days), ["vendorName"] = "Northwind" };
            ids.Add((await (await admin.Client.PostAsJsonAsync("/api/v1/systems", body)).JsonAsync()).Id());
        }

        return (host, ids[0], ids[1]);
    }

    private static async Task RunAsync(WebApplicationFactory<Program> host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var runner = scope.ServiceProvider.GetRequiredService<ReminderRunner>();
        var run = await runner.ClaimAsync(DateOnly.FromDateTime(DateTime.UtcNow), "test", "test");
        await runner.RunAsync(run!);
    }

    private object Settings(string? password = null, long? version = 0, string host = "smtp-relay.corp.riverton.example", int? port = null, bool enabled = true) => new
    {
        enabled,
        smtp = new { host, port = port ?? 587, security = "startTls", userName = "svc-vitals-mail", password },
        senderName = "VITALS",
        senderAddress = "vitals@riverton.example",
        runAt = "06:30",
        windows = new[] { 90, 30, 7 },
        overdueRepeatDays = 7,
        expectedVersion = version,
    };

    private object Relay(string? password = null) => new
    {
        enabled = false,
        smtp = new { host = "127.0.0.1", port = _relay.Port, security = "none", userName = (string?)null, password },
        senderName = "VITALS",
        senderAddress = "vitals@riverton.example",
        runAt = "07:00",
        windows = new[] { 90, 30, 7 },
        overdueRepeatDays = 7,
    };

    [Fact]
    public async Task Administrators_read_and_save_the_settings_and_the_password_is_never_returned()
    {
        var host = factory.With(("PublicAddress", "https://vitals.riverton.example"));
        var admin = await ApiSession.AdminAsync(host);

        var defaults = await (await admin.Client.GetAsync("/api/v1/settings/reminders")).JsonAsync();
        var saved = await admin.Client.PutAsJsonAsync("/api/v1/settings/reminders", Settings(RelayPassword));
        var savedText = await saved.Content.ReadAsStringAsync();
        var stale = await admin.Client.PutAsJsonAsync("/api/v1/settings/reminders", Settings(version: 0));
        var read = await admin.Client.GetStringAsync("/api/v1/settings/reminders");

        Assert.Equal((false, 587, "startTls", false, "07:00", 0L), (defaults["enabled"]!.GetValue<bool>(), defaults["smtp"]!["port"]!.GetValue<int>(), defaults["smtp"]!["security"]!.GetValue<string>(), defaults["smtp"]!["passwordSet"]!.GetValue<bool>(), defaults["runAt"]!.GetValue<string>(), defaults["version"]!.GetValue<long>()));
        Assert.Null(defaults["status"]!["nextRunAt"]);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var body = JsonNode.Parse(savedText)!;
        Assert.Equal((true, true, "06:30", 1L), (body["enabled"]!.GetValue<bool>(), body["smtp"]!["passwordSet"]!.GetValue<bool>(), body["runAt"]!.GetValue<string>(), body["version"]!.GetValue<long>()));
        Assert.NotNull(body["status"]!["nextRunAt"]);
        Assert.DoesNotContain(RelayPassword, savedText + read, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        var audit = await admin.Client.GetStringAsync("/api/v1/audit?entityType=Setting&pageSize=200");
        Assert.DoesNotContain(RelayPassword, audit, StringComparison.Ordinal);
        Assert.Contains("\"password\":{\"redacted\":true}", audit, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Saving_needs_the_version_and_keeps_the_rules()
    {
        var host = factory.With();
        var admin = await ApiSession.AdminAsync(host);

        var noVersion = await admin.Client.PutAsJsonAsync("/api/v1/settings/reminders", Settings(version: null));
        var bad = await admin.Client.PutAsJsonAsync("/api/v1/settings/reminders", Settings(host: "smtp relay"));

        Assert.Equal(["Send the version you read."], (await noVersion.ErrorsAsync())["expectedVersion"]);
        Assert.Equal(["Enter a host name or IP address, for example smtp-relay.example.org."], (await bad.ErrorsAsync())["smtp.host"]);
    }

    [Fact]
    public async Task Settings_the_configuration_sets_are_named_and_win()
    {
        var host = factory.With(("Reminders:Smtp:Host", "relay.config.riverton.example"), ("Reminders:Smtp:Port", "lots"));
        var admin = await ApiSession.AdminAsync(host);

        var settings = await (await admin.Client.GetAsync("/api/v1/settings/reminders")).JsonAsync();

        Assert.Equal(["smtp.host"], settings["configured"]!.AsArray().Select(n => n!.GetValue<string>()));
        Assert.Equal("relay.config.riverton.example", settings["smtp"]!["host"]!.GetValue<string>());
        Assert.Equal(["Reminders:Smtp:Port isn’t valid, so it was ignored. Use a port from 1 to 65535."], settings["configurationProblems"]!.AsArray().Select(n => n!.GetValue<string>()));
    }

    [Fact]
    public async Task A_test_email_goes_to_the_administrator_through_the_relay_on_the_page()
    {
        var host = factory.With(("PublicAddress", "https://vitals.riverton.example"));
        var admin = await ApiSession.AdminAsync(host);
        var noEmail = await admin.Client.PostAsJsonAsync("/api/v1/settings/reminders/test", Relay());
        var me = await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/me");
        await admin.Client.PutAsJsonAsync($"/api/v1/users/{me!.Id()}", new { displayName = "Marcus Lee", email = "marcus.lee@riverton.example", roles = new[] { "Administrator" }, isActive = true });

        var sent = await (await admin.Client.PostAsJsonAsync("/api/v1/settings/reminders/test", Relay())).JsonAsync();

        Assert.Equal([ReminderEndpoints.NoEmailMessage], (await noEmail.ErrorsAsync())["to"]);
        Assert.Equal((true, "marcus.lee@riverton.example"), (sent["delivered"]!.GetValue<bool>(), sent["to"]!.GetValue<string>()));
        var message = Assert.Single(_relay.Messages);
        Assert.Equal(["marcus.lee@riverton.example"], message.Recipients);
        Assert.Equal("VITALS test email", message.Mime.Subject);
        Assert.Contains("accepted it on port", message.Mime.TextBody, StringComparison.Ordinal);
        Assert.Equal(0, (await (await admin.Client.GetAsync("/api/v1/settings/reminders")).JsonAsync())["version"]!.GetValue<long>());
    }

    [Fact]
    public async Task A_test_email_that_fails_says_why_in_plain_words()
    {
        var host = factory.With(("PublicAddress", "https://vitals.riverton.example"));
        var admin = await ApiSession.AdminAsync(host);
        var me = await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/me");
        await admin.Client.PutAsJsonAsync($"/api/v1/users/{me!.Id()}", new { displayName = "Marcus Lee", email = "marcus.lee@riverton.example", roles = new[] { "Administrator" }, isActive = true });
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        var failed = await (await admin.Client.PostAsJsonAsync("/api/v1/settings/reminders/test", Settings(RelayPassword, host: "127.0.0.1", port: port))).JsonAsync();

        Assert.False(failed["delivered"]!.GetValue<bool>());
        Assert.Equal(("unreachable", $"Couldn’t reach 127.0.0.1 on port {port}"), (failed["problem"]!["kind"]!.GetValue<string>(), failed["problem"]!["title"]!.GetValue<string>()));
        Assert.Empty(_relay.Messages);
    }

    [Fact]
    public async Task The_preview_is_what_the_next_run_would_send_the_administrator_or_an_example_and_sends_nothing()
    {
        var (host, _, _) = await EstateAsync();
        var admin = await ApiSession.AdminAsync(host);
        var reader = await (await ApiSession.WithRoleAsync(host, Roles.Reader)).Client.GetAsync("/api/v1/reminders/preview");
        var editor = await (await ApiSession.WithRoleAsync(host, Roles.Editor)).Client.GetAsync("/api/v1/reminders/preview");

        var example = await (await admin.Client.GetAsync("/api/v1/reminders/preview")).JsonAsync();
        var me = await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/me");
        await admin.Client.PutAsJsonAsync($"/api/v1/users/{me!.Id()}", new { displayName = "Dana Whitfield", email = "Dana.Whitfield@riverton.example", roles = new[] { "Administrator" }, isActive = true });
        var mine = await (await admin.Client.GetAsync("/api/v1/reminders/preview")).JsonAsync();

        Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.Forbidden), (reader.StatusCode, editor.StatusCode));
        Assert.Equal(["html", "isExample", "subject", "text"], example.Select(p => p.Key).Order(StringComparer.Ordinal));
        Assert.Equal((true, "VITALS: 3 things need attention on Harbor HR and Permit Portal"), (example["isExample"]!.GetValue<bool>(), example["subject"]!.GetValue<string>()));
        Assert.Equal((false, "VITALS: 1 thing needs attention on Harbor HR"), (mine["isExample"]!.GetValue<bool>(), mine["subject"]!.GetValue<string>()));
        Assert.StartsWith("VITALS reminders · ", mine["text"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Contains("\n\nHello,\n", mine["text"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.StartsWith("<!DOCTYPE html>", mine["html"]!.GetValue<string>(), StringComparison.OrdinalIgnoreCase);
        Assert.Empty(_relay.Messages);
        Assert.Equal(0, (await (await admin.Client.GetAsync("/api/v1/reminders")).JsonAsync())["total"]!.GetValue<int>());
        Assert.Null((await (await admin.Client.GetAsync("/api/v1/settings/reminders")).JsonAsync())["status"]!["lastRun"]);
    }

    [Fact]
    public async Task Editors_acknowledge_a_reminder_readers_see_it_and_it_is_audited()
    {
        var (host, harbor, _) = await EstateAsync();
        var reader = await ApiSession.WithRoleAsync(host, Roles.Reader);
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);
        var request = new { recordId = harbor, subject = "expiry", fieldKey = "renewalDate", itemId = (Guid?)null, dueOn = Day(12), note = "Renewal quote received; purchasing has the order." };

        var forbidden = await reader.Client.PostAsJsonAsync("/api/v1/reminders/acknowledge", request);
        var noNote = await editor.Client.PostAsJsonAsync("/api/v1/reminders/acknowledge", request with { note = " " });
        var acknowledged = await (await editor.Client.PostAsJsonAsync("/api/v1/reminders/acknowledge", request)).JsonAsync();
        var reminders = await (await reader.Client.GetAsync($"/api/v1/records/{harbor}/reminders")).JsonAsync();
        var dashboard = await (await reader.Client.GetAsync("/api/v1/dashboard")).JsonAsync();
        var admin = await ApiSession.AdminAsync(host);
        var audit = await (await admin.Client.GetAsync($"/api/v1/audit?entityType=ReminderAcknowledgement&recordId={harbor}")).JsonAsync();

        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(["Say what was done, or what happens next."], (await noNote.ErrorsAsync())["note"]);
        Assert.Equal(("acknowledged", 30, 7), (acknowledged["state"]!.GetValue<string>(), acknowledged["window"]!.GetValue<int>(), acknowledged["next"]!["window"]!.GetValue<int>()));
        var item = reminders["items"]!.AsArray().Single(i => i!["id"] is not null)!;
        Assert.Equal(("acknowledged", "Renewal quote received; purchasing has the order."), (item["state"]!.GetValue<string>(), item["events"]![0]!["note"]!.GetValue<string>()));
        Assert.Equal(["dana.whitfield@riverton.example"], reminders["recipients"]!.AsArray().Select(r => r!["email"]!.GetValue<string>()));
        var row = dashboard["expiring"]!["items"]!.AsArray().Single(r => r!["record"]!["id"]!.GetValue<Guid>() == harbor)!;
        Assert.Equal(acknowledged["id"]!.GetValue<Guid>(), row["reminder"]!["id"]!.GetValue<Guid>());
        Assert.Equal("Renewal quote received; purchasing has the order.", row["reminder"]!["acknowledgement"]!["note"]!.GetValue<string>());
        Assert.Equal(1, audit["total"]!.GetValue<int>());
    }

    [Fact]
    public async Task There_is_nothing_to_acknowledge_for_a_date_that_isnt_the_record_s()
    {
        var (host, harbor, _) = await EstateAsync();
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);

        var changed = await editor.Client.PostAsJsonAsync("/api/v1/reminders/acknowledge", new { recordId = harbor, subject = "expiry", fieldKey = "renewalDate", dueOn = Day(13), note = "Done." });
        var missing = await editor.Client.GetAsync($"/api/v1/records/{Guid.CreateVersion7()}/reminders");

        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task The_log_lists_digests_acknowledgements_and_closings_and_filters_them()
    {
        _relay.RefusedRecipients["jordan.castillo@riverton.example"] = true;
        var (host, harbor, _) = await EstateAsync();
        await RunAsync(host);
        var admin = await ApiSession.AdminAsync(host);
        await admin.Client.PostAsJsonAsync("/api/v1/reminders/acknowledge", new { recordId = harbor, subject = "expiry", fieldKey = "renewalDate", dueOn = Day(12), note = "Renewal requested." });

        async Task<JsonObject> LogAsync(string query) => await (await admin.Client.GetAsync($"/api/v1/reminders{query}")).JsonAsync();
        var all = await LogAsync("");
        var notDelivered = await LogAsync("?state=notDelivered");
        var dana = await LogAsync("?person=DANA");
        var permit = await LogAsync("?record=permit");
        var acknowledged = await LogAsync("?state=acknowledged");
        var bad = await admin.Client.GetAsync("/api/v1/reminders?state=lost&days=8");
        var reader = await (await ApiSession.WithRoleAsync(host, Roles.Reader)).Client.GetAsync("/api/v1/reminders");

        Assert.Equal(3, all["total"]!.GetValue<int>());
        Assert.Equal(["acknowledged", "digest", "digest"], all["entries"]!.AsArray().Select(e => e!["kind"]!.GetValue<string>()));
        var refused = Assert.Single(notDelivered["entries"]!.AsArray())!;
        Assert.Equal(("jordan.castillo@riverton.example", "failed", true, "Permit Portal"), (refused["email"]!.GetValue<string>(), refused["deliveryState"]!.GetValue<string>(), refused["willRetry"]!.GetValue<bool>(), refused["items"]![0]!["recordName"]!.GetValue<string>()));
        Assert.Equal("The relay refused jordan.castillo@riverton.example: 550 5.1.1 No such mailbox", refused["problem"]!.GetValue<string>());
        Assert.Equal(["dana.whitfield@riverton.example"], dana["entries"]!.AsArray().Select(e => e!["email"]!.GetValue<string>()));
        Assert.Equal(1, permit["total"]!.GetValue<int>());
        Assert.Equal("Renewal requested.", Assert.Single(acknowledged["entries"]!.AsArray())!["note"]!.GetValue<string>());
        var run = Assert.Single(all["runs"]!.AsArray())!;
        Assert.Equal((2, 1, 1), (run["digests"]!.GetValue<int>(), run["delivered"]!.GetValue<int>(), run["failed"]!.GetValue<int>()));
        var errors = await bad.ErrorsAsync();
        Assert.Equal(["Choose delivered, notDelivered, acknowledged or closed."], errors["state"]);
        Assert.Equal(HttpStatusCode.Forbidden, reader.StatusCode);
        var status = (await (await admin.Client.GetAsync("/api/v1/settings/reminders")).JsonAsync())["status"]!;
        Assert.Equal((1, "jordan.castillo@riverton.example", 2, 2, 1), (status["waiting"]!.GetValue<int>(), status["firstWaiting"]!.GetValue<string>(), status["digestsLast30Days"]!.GetValue<int>(), status["peopleLast30Days"]!.GetValue<int>(), status["acknowledgedLast30Days"]!.GetValue<int>()));
    }
}
