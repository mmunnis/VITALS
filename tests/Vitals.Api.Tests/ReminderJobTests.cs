using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Vitals.Api.Hosting;
using Vitals.Api.Reminders;
using Vitals.Api.Tests.Support;
using Vitals.Data;
using Vitals.Data.Entities;
using Vitals.Email.Tests.Support;

namespace Vitals.Api.Tests;

/// <summary>
/// The daily reminder job end to end (sub-project 5 spec 6, "Job"): every server runs it, one sends; through MailKit to a
/// fake relay on this machine. The clock starts on Saturday, October 3, 2026 at 06:00 UTC, the servers' time zone; the
/// run time is 07:00.
/// </summary>
public sealed class ReminderJobTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>, IAsyncDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
    private readonly FakeSmtpServer _relay = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 10, 3, 6, 0, 0, TimeSpan.Zero));

    public async ValueTask DisposeAsync()
    {
        await _relay.DisposeAsync();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private static string Day(int days) => new DateOnly(2026, 10, 3).AddDays(days).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>A server on the shared database, with reminders on (unless not) through the fake relay, on the shared clock.</summary>
    private WebApplicationFactory<Program> Server(bool on = true) =>
        factory.With(
                ("ConnectionStrings:Vitals", $"Data Source={Path.Combine(_folder, "vitals.db")};Pooling=False"),
                (DataProtectionSetup.DatabaseKeysInTestsKey, "true"),
                ("Storage:BulkExportsPath", Path.Combine(_folder, $"bulk-{Guid.CreateVersion7():N}")),
                ("Reminders:Enabled", on ? "true" : "false"),
                ("Reminders:Smtp:Host", "127.0.0.1"),
                ("Reminders:Smtp:Port", _relay.Port.ToString(CultureInfo.InvariantCulture)),
                ("Reminders:Smtp:Security", "None"),
                ("Reminders:SenderAddress", "vitals@riverton.example"),
                ("Reminders:PublicBaseUrl", "https://vitals.riverton.example"),
                ("Reminders:RunAt", "07:00"))
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(_clock)));

    /// <summary>Harbor HR (Dana owns it) with a renewal 12 days off, and Permit Portal (Jordan) with one 30 days off.</summary>
    private static async Task EstateAsync(WebApplicationFactory<Program> host)
    {
        var templates = await host.ReferenceDataAsync();
        var admin = await ApiSession.AdminAsync(host);
        foreach (var (name, owner, renewal) in new[] { ("Harbor HR", "dana.whitfield@riverton.example", Day(12)), ("Permit Portal", "jordan.castillo@riverton.example", Day(30)) })
        {
            var body = RecordApi.NewSystem(templates.System, name);
            body["ownerName"] = owner.Split('.')[0];
            body["ownerEmail"] = owner;
            body["values"] = new JsonObject { ["renewalDate"] = renewal, ["vendorName"] = "Northwind" };
            Assert.Equal(HttpStatusCode.Created, (await admin.Client.PostAsJsonAsync("/api/v1/systems", body)).StatusCode);
        }
    }

    private static async Task<T> InScopeAsync<T>(WebApplicationFactory<Program> host, Func<VitalsDbContext, Task<T>> work)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<VitalsDbContext>());
    }

    /// <summary>
    /// Waits for the servers' jobs to finish this many runs, moving the clock on a poll at a time meanwhile, so a job that
    /// was between its run and its next minute's wait still wakes.
    /// </summary>
    private async Task<List<ReminderRunEntity>> FinishedRunsAsync(WebApplicationFactory<Program> host, int count)
    {
        for (var tries = 0; tries < 300; tries++)
        {
            var runs = await InScopeAsync(host, db => db.ReminderRuns.AsNoTracking().Where(r => r.State != ReminderRunState.Running).ToListAsync());
            if (runs.Count >= count)
            {
                return runs;
            }

            await Task.Delay(100);
            _clock.Advance(ReminderJob.PollEvery);
        }

        throw new TimeoutException("The reminder run didn't finish in 30 seconds.");
    }

    [Fact]
    public async Task Two_servers_on_one_database_send_each_person_one_digest_once()
    {
        await using var first = Server();
        await using var second = Server();
        await EstateAsync(first);
        _ = second.Services;

        // 07:00: both servers' jobs wake and race for the day's run.
        _clock.Advance(TimeSpan.FromHours(1));
        var runs = await FinishedRunsAsync(first, 1);
        var again = await Task.WhenAll(
            Task.Run(() => first.Services.GetRequiredService<ReminderJob>().RunDueAsync()),
            Task.Run(() => second.Services.GetRequiredService<ReminderJob>().RunDueAsync()));

        var run = Assert.Single(runs);
        Assert.Equal((new DateOnly(2026, 10, 3), ReminderRunState.Finished, 2, 2), (run.Day, run.State, run.Digests, run.Delivered));
        Assert.All(again, Assert.Null);
        Assert.Equal(["dana.whitfield@riverton.example", "jordan.castillo@riverton.example"], _relay.Messages.SelectMany(m => m.Recipients).Order());
        var dana = _relay.Messages.Single(m => m.Recipients[0].StartsWith("dana", StringComparison.Ordinal)).Mime;
        Assert.Equal("VITALS: 1 thing needs attention on Harbor HR", dana.Subject);
        Assert.Equal("vitals@riverton.example", dana.From.Mailboxes.Single().Address);
        Assert.Contains("https://vitals.riverton.example/systems/", dana.TextBody, StringComparison.Ordinal);
        Assert.Contains("?acknowledge=", dana.HtmlBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Nothing_runs_while_reminders_are_off()
    {
        await using var off = Server(on: false);
        await EstateAsync(off);
        _clock.Advance(TimeSpan.FromHours(2));

        var result = await off.Services.GetRequiredService<ReminderJob>().RunDueAsync();

        Assert.Null(result);
        Assert.Empty(await InScopeAsync(off, db => db.ReminderRuns.ToListAsync()));
    }

    [Fact]
    public async Task Nothing_runs_before_the_run_time()
    {
        await using var on = Server();
        await EstateAsync(on);
        _clock.Advance(TimeSpan.FromMinutes(59));

        var result = await on.Services.GetRequiredService<ReminderJob>().RunDueAsync();

        Assert.Null(result);
        Assert.Empty(await InScopeAsync(on, db => db.ReminderRuns.ToListAsync()));
        Assert.Empty(_relay.Messages);
    }

    [Fact]
    public async Task A_server_that_starts_after_the_run_time_runs_the_day_once_and_the_next_day_again()
    {
        _clock.Advance(TimeSpan.FromHours(3));
        await using (var setup = Server(on: false))
        {
            await EstateAsync(setup);
        }

        await using var server = Server();
        _ = server.Services;
        var today = await FinishedRunsAsync(server, 1);
        var again = await server.Services.GetRequiredService<ReminderJob>().RunDueAsync();
        _clock.Advance(TimeSpan.FromDays(1));
        var tomorrow = (await FinishedRunsAsync(server, 2)).Single(r => r.Day == new DateOnly(2026, 10, 4));

        Assert.Equal(2, Assert.Single(today).Delivered);
        Assert.Null(again);
        Assert.Equal((0, 0), (tomorrow.Digests, tomorrow.Delivered));
        Assert.Equal([new DateOnly(2026, 10, 3), new DateOnly(2026, 10, 4)], await InScopeAsync(server, db => db.ReminderRuns.OrderBy(r => r.Day).Select(r => r.Day).ToListAsync()));
        Assert.Equal(2, _relay.Messages.Count);
    }

    [Fact]
    public async Task An_address_the_relay_refuses_is_tried_again_at_the_next_run()
    {
        _relay.RefusedRecipients["jordan.castillo@riverton.example"] = true;
        await using var server = Server();
        await EstateAsync(server);

        _clock.Advance(TimeSpan.FromHours(1));
        await FinishedRunsAsync(server, 1);
        _relay.RefusedRecipients.Clear();
        _clock.Advance(TimeSpan.FromDays(1));
        await FinishedRunsAsync(server, 2);

        var jordan = await InScopeAsync(server, db => db.ReminderDeliveries.SingleAsync(d => d.Email == "jordan.castillo@riverton.example"));
        Assert.Equal((ReminderDeliveryState.Delivered, 2, "The relay refused jordan.castillo@riverton.example: 550 5.1.1 No such mailbox"), (jordan.State, jordan.Attempts, jordan.Problem));
        Assert.Equal(["dana.whitfield@riverton.example", "jordan.castillo@riverton.example"], _relay.Messages.SelectMany(m => m.Recipients));
    }
}
