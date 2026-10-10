using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Vitals.Api.Audit;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests;

/// <summary>
/// How long sign-in activity is kept (the audit history spec, 3.4; choices 8 and 9): Settings' estimate of what a period
/// would remove, and the daily clean-up on the server, logged as VITALS'.
/// </summary>
public class AuditRetentionTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    /// <summary>Saturday, October 10, 2026, 01:00: an hour before the clean-up's time.</summary>
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 10, 10, 1, 0, 0, TimeSpan.Zero));

    private WebApplicationFactory<Program> Host()
    {
        _clock.SetLocalTimeZone(TimeZoneInfo.Utc);
        return factory.With().WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(_clock)));
    }

    private async Task SignInsAsync(WebApplicationFactory<Program> host, params int[] daysAgo)
    {
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
        foreach (var days in daysAgo)
        {
            db.AuditEvents.Add(new AuditEventEntity
            {
                At = _clock.GetUtcNow().UtcDateTime.AddDays(-days),
                UserId = Guid.NewGuid(),
                UserName = "Rob Tanaka",
                EntityType = AuditEntityTypes.User,
                EntityId = Guid.NewGuid().ToString(),
                Action = AuditAction.SignIn,
                Changes = """{"with":"password"}""",
            });
        }

        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Settings_learns_what_a_shorter_period_would_remove()
    {
        await using var host = Host();
        await SignInsAsync(host, 400, 401, 402, 100);
        var admin = await ApiSession.AdminAsync(host);

        var kept = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/audit/retention"))!;
        var shorter = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/audit/retention?days=90"))!;

        Assert.Equal((365, 365, 3), (kept["days"]!.GetValue<int>(), kept["keptDays"]!.GetValue<int>(), kept["removes"]!.GetValue<int>()));
        Assert.Equal((90, 4, "02:00:00"), (shorter["days"]!.GetValue<int>(), shorter["removes"]!.GetValue<int>(), shorter["runsAt"]!.GetValue<string>()));
        Assert.Equal(new DateTime(2026, 7, 12, 1, 0, 0, DateTimeKind.Utc), shorter["before"]!.GetValue<DateTime>());
        Assert.Equal(new DateTime(2025, 9, 3, 1, 0, 0, DateTimeKind.Utc), kept["firstAt"]!.GetValue<DateTime>());
    }

    [Fact]
    public async Task The_estimate_is_for_administrators_and_a_period_from_30_to_3650_days()
    {
        await using var host = Host();
        var admin = await ApiSession.AdminAsync(host);
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);

        Assert.Equal(["Use a whole number of days from 30 to 3,650."], (await (await admin.Client.GetAsync("/api/v1/audit/retention?days=20")).ErrorsAsync())["days"]);
        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.GetAsync("/api/v1/audit/retention")).StatusCode);
    }

    [Fact]
    public async Task Each_server_runs_the_clean_up_after_two_and_one_removes_old_sign_in_activity_and_says_so()
    {
        await using var host = Host();
        await SignInsAsync(host, 400, 401, 10);
        var admin = await ApiSession.AdminAsync(host);
        var job = host.Services.GetRequiredService<AuditCleanupJob>();
        Assert.Null(await job.RunDueAsync());

        // The job polls every ten minutes: past 02:00 one poll runs it.
        JsonArray saves = [];
        for (var poll = 0; poll < 100 && saves.Count == 0; poll++)
        {
            _clock.Advance(AuditCleanupJob.PollEvery);
            await Task.Delay(100);
            saves = (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/audit/saves?area=signIn&who=automatic"))!["saves"]!.AsArray();
        }

        Assert.Null(await job.RunDueAsync());
        var prune = Assert.Single(saves)!["events"]![0]!;
        Assert.Equal(("prune", "Sign-in activity", 2), (prune["action"]!.GetValue<string>(), prune["what"]!.GetValue<string>(), prune["changes"]!["removed"]!.GetValue<int>()));
        Assert.Equal(0, (await admin.Client.GetFromJsonAsync<JsonObject>("/api/v1/audit/retention"))!["removes"]!.GetValue<int>());
    }
}
