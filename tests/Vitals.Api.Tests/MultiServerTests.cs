using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Exports;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;
using Vitals.Core.Export;
using Vitals.Data;
using Vitals.Data.Entities;
using Vitals.Export;

namespace Vitals.Api.Tests;

/// <summary>
/// Two servers on one database (the multi-server spec, 6): someone signed in on one is signed in on the other, a file
/// uploaded on one downloads from the other, and a bulk export asked for on one runs once, on whichever server takes
/// it, and downloads from the other, even when the server running it stops halfway.
/// </summary>
public sealed class MultiServerTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>, IDisposable
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52];

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    /// <summary>A server on the shared database, with the keys in the database as every real server has them.</summary>
    private WebApplicationFactory<Program> Server(Action<IServiceCollection>? services = null) =>
        factory.With(
                ("ConnectionStrings:Vitals", $"Data Source={Path.Combine(_folder, "vitals.db")};Pooling=False"),
                (DataProtectionSetup.DatabaseKeysInTestsKey, "true"),
                ("Storage:BulkExportsPath", Path.Combine(_folder, $"bulk-{Guid.CreateVersion7():N}")))
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services ?? (_ => { })));

    /// <summary>The same browser, sent to the other server by the load balancer: the same cookies.</summary>
    private static ApiSession SameBrowser(ApiSession session, WebApplicationFactory<Program> server)
    {
        var other = new ApiSession(server);
        other.Cookies.Add(session.Cookies.GetAllCookies());
        return other;
    }

    private static async Task<JsonObject> FinishedAsync(ApiSession session, Guid id)
    {
        for (var tries = 0; tries < 600; tries++)
        {
            var job = (await session.Client.GetFromJsonAsync<JsonObject>($"/api/v1/exports/bulk/{id}"))!;
            if (job["state"]!.GetValue<string>() is not ("waiting" or "running"))
            {
                return job;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException("The bulk export didn't finish in a minute.");
    }

    private static async Task<T> InScopeAsync<T>(WebApplicationFactory<Program> host, Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider);
    }

    [Fact]
    public async Task Someone_signed_in_on_one_server_is_signed_in_on_the_other_and_their_changes_are_accepted_there()
    {
        await using var first = Server();
        await using var second = Server();
        var templates = await first.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(first, Roles.Editor);

        var onSecond = SameBrowser(editor, second);
        var me = await onSecond.Client.GetAsync("/api/v1/me");
        var created = await onSecond.Client.PostAsJsonAsync("/api/v1/systems", RecordApi.NewSystem(templates.System, "Harbor HR"));

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("Harbor HR", (await editor.Client.GetFromJsonAsync<JsonObject>($"/api/v1/systems/{(await created.JsonAsync()).Id()}"))!["name"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_file_uploaded_on_one_server_downloads_from_the_other()
    {
        await using var first = Server();
        await using var second = Server();
        var templates = await first.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(first, Roles.Editor);
        var system = await editor.CreateSystemAsync(templates.System, "Harbor HR");
        var file = new ByteArrayContent(Png);
        file.Headers.ContentType = MediaTypeHeaderValue.Parse("image/png");

        var uploaded = await (await editor.Client.PostAsync($"/api/v1/records/{system.Id()}/attachments", new MultipartFormDataContent { { file, "file", "diagram.png" } })).JsonAsync();
        var download = await SameBrowser(editor, second).Client.GetAsync($"/api/v1/attachments/{uploaded.Id()}");

        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(Png, await download.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task A_bulk_export_asked_for_on_one_server_runs_once_and_downloads_from_the_other()
    {
        await using var first = Server();
        await using var second = Server();
        var templates = await first.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(first, Roles.Editor);
        Guid[] systems = [(await editor.CreateSystemAsync(templates.System, "Harbor HR")).Id(), (await editor.CreateSystemAsync(templates.System, "Keystone Access")).Id()];
        var reader = await ApiSession.WithRoleAsync(first, Roles.Reader);

        var id = (await (await reader.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "json", systemIds = systems })).JsonAsync()).Id();
        var onSecond = SameBrowser(reader, second);
        var ready = await FinishedAsync(onSecond, id);
        var download = await onSecond.Client.GetAsync($"/api/v1/exports/bulk/{id}/file");

        Assert.Equal(("ready", 2), (ready["state"]!.GetValue<string>(), ready["systemFiles"]!.GetValue<int>()));
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(ready["sizeBytes"]!.GetValue<long>(), (await download.Content.ReadAsByteArrayAsync()).LongLength);
        var (attempt, exports) = await InScopeAsync(first, async s =>
        {
            var db = s.GetRequiredService<VitalsDbContext>();
            var job = await db.BulkExportJobs.SingleAsync(j => j.Id == id);
            var audited = await db.AuditEvents.CountAsync(e => e.EntityType == "System" && e.Action == AuditAction.Export && e.Changes.Contains(id.ToString()));
            return (job.Attempt, audited);
        });
        Assert.Equal((1, 2), (attempt, exports));
    }

    [Fact]
    public async Task A_bulk_export_whose_server_stops_halfway_is_taken_over_by_another_and_downloads_from_it()
    {
        var gate = new GateRenderer();
        await using var first = Server(services => services.AddSingleton<IExportRenderer>(gate));
        await using var second = Server();
        var templates = await first.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(first, Roles.Editor);
        Guid[] systems = [(await editor.CreateSystemAsync(templates.System, "Harbor HR")).Id(), (await editor.CreateSystemAsync(templates.System, "Keystone Access")).Id()];
        var reader = await ApiSession.WithRoleAsync(first, Roles.Reader);
        var id = (await (await reader.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "md", systemIds = systems })).JsonAsync()).Id();
        var onSecond = SameBrowser(reader, second);
        JsonObject ready;
        try
        {
            await gate.Entered.WaitAsync(TimeSpan.FromSeconds(30));

            // The first server stops answering: its lease runs out, as when it dies (it renews only every 30 seconds).
            await InScopeAsync(first, s => s.GetRequiredService<VitalsDbContext>().BulkExportJobs.Where(j => j.Id == id)
                .ExecuteUpdateAsync(u => u.SetProperty(j => j.LeaseUntil, DateTime.UtcNow.AddSeconds(-1))));
            await second.Services.GetRequiredService<BulkExportWorker>().RunOnceAsync();
            ready = await FinishedAsync(onSecond, id);
        }
        catch
        {
            gate.Open();
            throw;
        }

        Assert.Equal(("ready", 2), (ready["state"]!.GetValue<string>(), ready["systemFiles"]!.GetValue<int>()));
        var download = await onSecond.Client.GetAsync($"/api/v1/exports/bulk/{id}/file");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(ready["sizeBytes"]!.GetValue<long>(), (await download.Content.ReadAsByteArrayAsync()).LongLength);

        // The first server comes back to life: it finds the job taken over, discards what it made and changes nothing.
        gate.Open();
        var worker = first.Services.GetRequiredService<BulkExportWorker>();
        for (var tries = 0; tries < 200 && worker.Current is not null; tries++)
        {
            await Task.Delay(50);
        }

        var job = (await InScopeAsync(second, s => s.GetRequiredService<BulkExportQueue>().FindAsync(id)))!;
        Assert.Null(worker.Current);
        Assert.Equal(2, job.Attempt);
        Assert.Contains(job.State, new[] { BulkExportState.Ready, BulkExportState.Removed });
        Assert.False(File.Exists(first.Services.GetRequiredService<BulkExportFiles>().PathOf(id)));
        Assert.Equal(0, await InScopeAsync(second, s => s.GetRequiredService<VitalsDbContext>().BulkExportChunks.CountAsync(c => c.JobId == id && c.Attempt == 1)));
    }

    /// <summary>Holds every system's file until the test opens it, so a job is surely running.</summary>
    private sealed class GateRenderer : IExportRenderer
    {
        private readonly TaskCompletionSource _open = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly SemaphoreSlim _entered = new(0);

        public Task Entered => _entered.WaitAsync();

        public void Open() => _open.TrySetResult();

        public RenderedExport Render(ExportBundle bundle, ExportTheme theme)
        {
            _entered.Release();
            _open.Task.Wait();
            return new ExportRenderer().Render(bundle, theme);
        }
    }
}
