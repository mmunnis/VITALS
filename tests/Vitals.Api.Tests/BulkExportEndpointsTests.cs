using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UglyToad.PdfPig;
using Vitals.Api.Auth;
using Vitals.Api.Endpoints;
using Vitals.Api.Exports;
using Vitals.Api.Http;
using Vitals.Api.Tests.Support;
using Vitals.Core.Export;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Seeding;
using Vitals.Export;

namespace Vitals.Api.Tests;

/// <summary>
/// POST exports/bulk, GET exports/bulk/{id}, …/latest and …/{id}/file (sub-project 3 spec 3c, 4, 5, 6, 9): chosen
/// systems for anyone who can read them, every system for Administrators, one a person, in turn, each person's own.
/// </summary>
public sealed class BulkExportEndpointsTests(SampleDataFactory samples) : IClassFixture<SampleDataFactory>, IDisposable
{
    private readonly List<string> _folders = [];

    public void Dispose()
    {
        foreach (var folder in _folders.Where(Directory.Exists))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>A host of the sample data with other services and settings, and a bulk exports folder of its own.</summary>
    private WebApplicationFactory<Program> Host(Action<IServiceCollection> services, params (string Key, string Value)[] settings)
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-bulk-{Guid.CreateVersion7():N}");
        _folders.Add(folder);
        return samples.Seeded.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Storage:BulkExportsPath", folder);
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }

            builder.ConfigureTestServices(services);
        });
    }

    private static string Today => DateTime.UtcNow.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private Task<Guid> IdAsync(string name) => samples.IdAsync(name);

    private static async Task<JsonObject> StartAsync(ApiSession session, object body, HttpStatusCode expected = HttpStatusCode.Accepted)
    {
        var response = await session.Client.PostAsJsonAsync("/api/v1/exports/bulk", body);
        Assert.Equal(expected, response.StatusCode);
        return await response.JsonAsync();
    }

    private static async Task<JsonObject> JobAsync(ApiSession session, Guid id) =>
        (await session.Client.GetFromJsonAsync<JsonObject>($"/api/v1/exports/bulk/{id}"))!;

    private static string State(JsonObject job) => job["state"]!.GetValue<string>();

    /// <summary>Follows a job until it is neither waiting nor running.</summary>
    private static async Task<JsonObject> FinishedAsync(ApiSession session, Guid id)
    {
        for (var tries = 0; tries < 600; tries++)
        {
            var job = await JobAsync(session, id);
            if (State(job) is not ("waiting" or "running"))
            {
                return job;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException("The bulk export didn't finish in a minute.");
    }

    private static async Task<List<string>> SystemNamesAsync(WebApplicationFactory<Program> host, bool archived)
    {
        using var scope = host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().Records.OfType<SystemRecord>().Where(s => archived || !s.IsArchived).Select(s => s.Name).ToListAsync();
    }

    private static async Task<ZipArchive> DownloadAsync(ApiSession session, Guid id)
    {
        var response = await session.Client.GetAsync($"/api/v1/exports/bulk/{id}/file");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return new ZipArchive(new MemoryStream(await response.Content.ReadAsByteArrayAsync()));
    }

    private static string Text(ZipArchive zip, string name) => new StreamReader(zip.GetEntry(name)!.Open()).ReadToEnd();

    [Fact]
    public async Task A_reader_exports_the_systems_they_chose_follows_it_and_downloads_its_zip_once()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        var me = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/me"))!["displayName"]!.GetValue<string>();
        Guid[] chosen = [await IdAsync(SampleData.SqlClus01), await IdAsync(SampleData.HarborHr)];

        var response = await reader.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "html", systemIds = chosen.Append(chosen[0]) });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var started = await response.JsonAsync();
        var id = started.Id();
        Assert.Equal($"/api/v1/exports/bulk/{id}", response.Headers.Location!.OriginalString);
        Assert.Contains(State(started), new[] { "waiting", "running" });
        Assert.Equal(("html", false, 2, me), (started["format"]!.GetValue<string>(), started["includeArchived"]!.GetValue<bool>(), started["chosenCount"]!.GetValue<int>(), started["startedBy"]!.GetValue<string>()));
        var ready = await FinishedAsync(reader, id);
        Assert.Equal("ready", State(ready));
        Assert.Equal((2, 2, 2, 0), (ready["total"]!.GetValue<int>(), ready["done"]!.GetValue<int>(), ready["systemFiles"]!.GetValue<int>(), ready["notExported"]!.AsArray().Count));
        Assert.Null(ready["placeInLine"]);
        Assert.Equal($"vitals-export-{Today}.zip", ready["fileName"]!.GetValue<string>());
        Assert.Equal(ready["finishedAt"]!.GetValue<DateTime>().AddDays(1), ready["expiresAt"]!.GetValue<DateTime>());
        Assert.Equal(id, (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/exports/bulk/latest"))!["job"]!.Id());

        var file = await reader.Client.GetAsync($"/api/v1/exports/bulk/{id}/file");

        Assert.Equal(HttpStatusCode.OK, file.StatusCode);
        Assert.Equal(("application/zip", "attachment", $"vitals-export-{Today}.zip"), (file.Content.Headers.ContentType!.MediaType, file.Content.Headers.ContentDisposition!.DispositionType, file.Content.Headers.ContentDisposition.FileNameStar));
        Assert.True(file.Headers.CacheControl!.NoStore);
        var bytes = await file.Content.ReadAsByteArrayAsync();
        Assert.Equal(ready["sizeBytes"]!.GetValue<long>(), bytes.LongLength);
        using var zip = new ZipArchive(new MemoryStream(bytes));
        Assert.Equal(["Harbor-HR.html", "SQLCLUS01.html", "vitals-export.json", "README.txt"], zip.Entries.Select(e => e.FullName));
        var readme = Text(zip, "README.txt");
        Assert.Contains($"by {me}.", readme, StringComparison.Ordinal);
        Assert.Contains("The systems chosen (2)\n- Harbor HR: Harbor-HR.html\n- SQLCLUS01: SQLCLUS01.html\n", readme, StringComparison.Ordinal);

        // Sent once: the file is removed, and the job says so.
        await WaitAsync(async () => State(await JobAsync(reader, id)) == "removed");
        Assert.Equal("downloaded", (await JobAsync(reader, id))["removedBecause"]!.GetValue<string>());
        Assert.False(File.Exists(samples.Seeded.Services.GetRequiredService<BulkExportFiles>().PathOf(id)));
        var again = await reader.Client.GetAsync($"/api/v1/exports/bulk/{id}/file");
        Assert.Equal(BulkExportEndpoints.GoneTitle, await again.ProblemTitleAsync(HttpStatusCode.NotFound));
    }

    [Fact]
    public async Task Every_system_is_for_administrators_and_holds_every_active_one()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        var editor = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Editor);
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        var active = await SystemNamesAsync(samples.Seeded, archived: false);

        var asReader = await reader.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "html" });
        var asEditor = await editor.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "html", includeArchived = true });
        var id = (await StartAsync(admin, new { format = "html" })).Id();

        Assert.Equal(BulkExportEndpoints.EveryTitle, await asReader.ProblemTitleAsync(HttpStatusCode.Forbidden));
        Assert.Equal(BulkExportEndpoints.EveryTitle, await asEditor.ProblemTitleAsync(HttpStatusCode.Forbidden));
        Assert.Null((await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/exports/bulk/latest"))!["job"]);
        var ready = await FinishedAsync(admin, id);
        Assert.Equal((active.Count, (int?)null), (ready["systemFiles"]!.GetValue<int>(), ready["chosenCount"]?.GetValue<int>()));
        using var zip = await DownloadAsync(admin, id);
        Assert.Contains("Harbor-HR.html", zip.Entries.Select(e => e.FullName));
        Assert.DoesNotContain("PeopleTrack.html", zip.Entries.Select(e => e.FullName));
        Assert.Equal(active.Count + 2, zip.Entries.Count);
        Assert.Contains($"The systems ({active.Count})\n", Text(zip, "README.txt"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Asking_downloading_and_each_system_exported_are_in_the_audit_log()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        var harbor = await IdAsync(SampleData.HarborHr);
        var keystone = await IdAsync(SampleData.KeystoneAccess);
        var id = (await StartAsync(reader, new { format = "md", systemIds = new[] { keystone, harbor } })).Id();
        var ready = await FinishedAsync(reader, id);

        using var zip = await DownloadAsync(reader, id);

        var events = (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?entityType=BulkExport&entityId={id}"))!["items"]!.AsArray();
        Assert.Equal(["export", "create"], events.Select(e => e!["action"]!.GetValue<string>()));
        Assert.Equal($$"""{"format":"md","systemIds":["{{harbor}}","{{keystone}}"]}""", events[1]!["changes"]!.ToJsonString());
        Assert.Equal($$"""{"format":"md","systems":2,"fileName":"vitals-export-{{Today}}.zip"}""", events[0]!["changes"]!.ToJsonString());
        Assert.Equal(2, ready["systemFiles"]!.GetValue<int>());
        var exported = (await admin.Client.GetFromJsonAsync<JsonObject>($"/api/v1/audit?entityType=System&entityId={harbor}&action=export"))!["items"]!.AsArray();
        var mine = exported.Single(e => e!["changes"]!["bulkExport"]?.GetValue<string>() == id.ToString())!;
        Assert.Equal(("Harbor-HR.md", false, false), (mine["changes"]!["fileName"]!.GetValue<string>(), mine["changes"]!["includeAttachments"]!.GetValue<bool>(), mine["changes"]!["includeSensitive"]!.GetValue<bool>()));
    }

    [Fact]
    public async Task Archived_systems_are_in_every_system_only_when_asked_for_and_a_chosen_one_always_marked_archived()
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        var all = await SystemNamesAsync(samples.Seeded, archived: true);
        var every = (await StartAsync(admin, new { format = "md", includeArchived = true })).Id();
        var chosen = (await StartAsync(reader, new { format = "md", systemIds = new[] { await IdAsync(SampleData.PeopleTrack) } })).Id();
        Assert.Equal(all.Count, (await FinishedAsync(admin, every))["systemFiles"]!.GetValue<int>());
        Assert.Equal("ready", State(await FinishedAsync(reader, chosen)));

        using var zip = await DownloadAsync(admin, every);
        using var one = await DownloadAsync(reader, chosen);

        Assert.Contains("Archived", Text(zip, "PeopleTrack.md"), StringComparison.Ordinal);
        var envelopes = JsonNode.Parse(zip.GetEntry("vitals-export.json")!.Open())!.AsArray();
        Assert.Equal(all.Order(StringComparer.Ordinal), envelopes.Select(e => e!["record"]!["name"]!.GetValue<string>()).Order(StringComparer.Ordinal));
        Assert.Equal(["PeopleTrack.md", "vitals-export.json", "README.txt"], one.Entries.Select(e => e.FullName));
        Assert.Contains("- PeopleTrack: PeopleTrack.md (archived)\n", Text(one, "README.txt"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("html")]
    [InlineData("pdf")]
    [InlineData("docx")]
    [InlineData("md")]
    [InlineData("json")]
    public async Task No_secret_value_and_no_attachment_reaches_a_bulk_export(string format)
    {
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        var id = (await StartAsync(admin, new { format, includeArchived = true })).Id();
        Assert.Equal("ready", State(await FinishedAsync(admin, id)));

        using var zip = await DownloadAsync(admin, id);

        var texts = new List<string>();
        foreach (var entry in zip.Entries)
        {
            Assert.DoesNotContain('/', entry.FullName);
            using var copy = new MemoryStream();
            await entry.Open().CopyToAsync(copy);
            var bytes = copy.ToArray();
            texts.AddRange(Path.GetExtension(entry.Name) switch
            {
                ".docx" => new ZipArchive(new MemoryStream(bytes)).Entries.Select(e => new StreamReader(e.Open(), Encoding.Latin1).ReadToEnd()),
                ".pdf" => PdfDocument.Open(bytes).GetPages().Select(p => string.Join(" ", p.GetWords().Select(w => w.Text))),
                _ => [Encoding.UTF8.GetString(bytes)],
            });
        }

        Assert.All(texts, text => Assert.DoesNotContain(SampleData.SftpSecretValue, text, StringComparison.Ordinal));
        Assert.Contains(texts, text => text.Contains("Harbor HR", StringComparison.Ordinal));
        var envelope = JsonNode.Parse(zip.GetEntry("vitals-export.json")!.Open())!.AsArray()[0]!;
        Assert.Equal(("json", false, false), (envelope["options"]!["format"]!.GetValue<string>(), envelope["options"]!["includeAttachments"]!.GetValue<bool>(), envelope["options"]!["includeSensitive"]!.GetValue<bool>()));
    }

    [Theory]
    [InlineData("{}", "format", "Choose a format: html, pdf, docx, md, json.")]
    [InlineData("""{"format":"rtf","systemIds":["0199a000-0000-7000-8000-000000000001"]}""", "format", "Choose a format: html, pdf, docx, md, json.")]
    [InlineData("""{"format":"pdf","includeSensitive":true,"systemIds":["0199a000-0000-7000-8000-000000000001"]}""", "includeSensitive", BulkExportEndpoints.UnknownOptionMessage)]
    [InlineData("""{"format":"pdf","systemIds":[]}""", "systemIds", BulkExportEndpoints.NoSystemsMessage)]
    [InlineData("""{"format":"pdf","systemIds":["0199a000-0000-7000-8000-000000000001"],"includeArchived":true}""", "includeArchived", BulkExportEndpoints.ArchivedWithChosenMessage)]
    public async Task A_missing_or_unknown_format_or_option_is_a_400_at_its_name(string body, string field, string message)
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);

        var response = await reader.Client.PostAsync("/api/v1/exports/bulk", RecordApi.RawJson(body));

        Assert.Equal([message], (await response.ErrorsAsync())[field]);
    }

    [Fact]
    public async Task Chosen_ids_must_be_systems_and_at_most_a_thousand()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        var harbor = await IdAsync(SampleData.HarborHr);
        var feed = await IdAsync(SampleData.PayrollExportFeed);

        var component = await reader.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "pdf", systemIds = new[] { harbor, feed } });
        var unknown = await reader.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "pdf", systemIds = new[] { harbor, Guid.CreateVersion7(), Guid.CreateVersion7() } });
        var many = await reader.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "pdf", systemIds = Enumerable.Range(0, BulkExportEndpoints.MaxSystems + 1).Select(_ => Guid.CreateVersion7()) });

        Assert.Equal(["1 of these isn't a system in VITALS: deleted since it was chosen, or not a system. Choose the systems again."], (await component.ErrorsAsync())["systemIds"]);
        Assert.Equal(["2 of these aren't systems in VITALS: deleted since it was chosen, or not a system. Choose the systems again."], (await unknown.ErrorsAsync())["systemIds"]);
        Assert.Equal(["Choose at most 1,000 systems for one bulk export."], (await many.ErrorsAsync())["systemIds"]);
        Assert.Null((await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/exports/bulk/latest"))!["job"]);
    }

    [Fact]
    public async Task An_unknown_job_and_someone_elses_are_a_404()
    {
        var owner = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        var other = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        var admin = await ApiSession.AdminAsync(samples.Seeded);
        var id = (await StartAsync(owner, new { format = "json", systemIds = new[] { await IdAsync(SampleData.HarborHr) } })).Id();
        Assert.Equal("ready", State(await FinishedAsync(owner, id)));

        foreach (var session in new[] { other, admin })
        {
            var status = await session.Client.GetAsync($"/api/v1/exports/bulk/{id}");
            var file = await session.Client.GetAsync($"/api/v1/exports/bulk/{id}/file");
            Assert.Equal(BulkExportEndpoints.MissingTitle, await status.ProblemTitleAsync(HttpStatusCode.NotFound));
            Assert.Equal(BulkExportEndpoints.MissingTitle, await file.ProblemTitleAsync(HttpStatusCode.NotFound));
        }

        Assert.Null((await other.Client.GetFromJsonAsync<JsonObject>("/api/v1/exports/bulk/latest"))!["job"]);
        Assert.Equal(BulkExportEndpoints.MissingTitle, await (await owner.Client.GetAsync($"/api/v1/exports/bulk/{Guid.CreateVersion7()}")).ProblemTitleAsync(HttpStatusCode.NotFound));
        Assert.Equal("ready", State(await JobAsync(owner, id)));
    }

    [Fact]
    public async Task It_needs_a_signed_in_reader_and_the_antiforgery_token()
    {
        var anonymous = await ApiSession.StartAsync(samples.Seeded);
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        reader.SendXsrfHeader = false;

        var start = await anonymous.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "html", systemIds = new[] { Guid.CreateVersion7() } });
        var latest = await anonymous.Client.GetAsync("/api/v1/exports/bulk/latest");
        var withoutToken = await reader.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "html", systemIds = new[] { await IdAsync(SampleData.HarborHr) } });

        Assert.Equal((HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized), (start.StatusCode, latest.StatusCode));
        Assert.Equal(AntiforgeryMiddleware.Title, await withoutToken.ProblemTitleAsync(HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task One_a_person_run_in_turn_and_a_file_waits_until_it_is_finished()
    {
        var gate = new GateRenderer();
        using var slow = Host(services => services.AddSingleton<IExportRenderer>(gate));
        var ana = await ApiSession.WithRoleAsync(slow, Roles.Reader);
        var marcus = await ApiSession.WithRoleAsync(slow, Roles.Reader);
        var harbor = await SampleDataFactory.IdAsync(slow, SampleData.HarborHr);
        var keystone = await SampleDataFactory.IdAsync(slow, SampleData.KeystoneAccess);
        var first = (await StartAsync(ana, new { format = "html", systemIds = new[] { harbor, keystone } })).Id();
        await gate.Entered.WaitAsync(TimeSpan.FromSeconds(30));

        var second = await ana.Client.PostAsJsonAsync("/api/v1/exports/bulk", new { format = "pdf", systemIds = new[] { harbor } });
        var theirs = await StartAsync(marcus, new { format = "md", systemIds = new[] { keystone } });
        var early = await ana.Client.GetAsync($"/api/v1/exports/bulk/{first}/file");
        var running = await JobAsync(ana, first);
        var waiting = await JobAsync(marcus, theirs.Id());

        var problem = await second.JsonAsync();
        Assert.Equal((409, BulkExportEndpoints.ActiveTitle, first), (problem["status"]!.GetValue<int>(), problem["title"]!.GetValue<string>(), problem[BulkExportEndpoints.ActiveJobExtension]!.GetValue<Guid>()));
        Assert.Equal(("waiting", 2), (State(theirs), theirs["placeInLine"]!.GetValue<int>()));
        Assert.Equal(("waiting", 2), (State(waiting), waiting["placeInLine"]!.GetValue<int>()));
        Assert.Equal(BulkExportEndpoints.NotReadyTitle, await early.ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal(BulkExportEndpoints.NotReadyTitle, await (await marcus.Client.GetAsync($"/api/v1/exports/bulk/{theirs.Id()}/file")).ProblemTitleAsync(HttpStatusCode.Conflict));
        Assert.Equal(("running", 0, 2, SampleData.HarborHr), (State(running), running["done"]!.GetValue<int>(), running["total"]!.GetValue<int>(), running["current"]!.GetValue<string>()));

        // Meanwhile people's own changes are theirs: the job acts as its owner only for its own work.
        var editor = await ApiSession.WithRoleAsync(slow, Roles.Editor);
        var editorName = (await editor.Client.GetFromJsonAsync<JsonObject>("/api/v1/me"))!["displayName"]!.GetValue<string>();
        using (var scope = slow.Services.CreateScope())
        {
            var template = await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().Records.Where(r => r.Name == SampleData.HarborHr).Select(r => r.TemplateId).SingleAsync();
            Assert.Equal(editorName, (await editor.CreateSystemAsync(template))["createdBy"]!.GetValue<string>());
        }

        gate.Open();
        Assert.Equal("ready", State(await FinishedAsync(ana, first)));
        Assert.Equal("ready", State(await FinishedAsync(marcus, theirs.Id())));
        var next = (await StartAsync(ana, new { format = "json", systemIds = new[] { keystone } })).Id();
        await FinishedAsync(ana, next);
        var replaced = await JobAsync(ana, first);
        Assert.Equal(("removed", "replaced"), (State(replaced), replaced["removedBecause"]!.GetValue<string>()));
        Assert.Equal("ready", State(await JobAsync(marcus, theirs.Id())));
    }

    [Fact]
    public async Task A_chosen_system_deleted_while_the_export_waited_is_named_in_the_readme()
    {
        var gate = new GateRenderer();
        using var slow = Host(services => services.AddSingleton<IExportRenderer>(gate));
        var editor = await ApiSession.WithRoleAsync(slow, Roles.Editor);
        var reader = await ApiSession.WithRoleAsync(slow, Roles.Reader);
        var harbor = await SampleDataFactory.IdAsync(slow, SampleData.HarborHr);
        var template = await TemplateOfAsync(slow, harbor);
        var doomed = (await editor.CreateSystemAsync(template, "Zz Retired Kiosk")).Id();
        var id = (await StartAsync(reader, new { format = "html", systemIds = new[] { harbor, doomed } })).Id();
        await gate.Entered.WaitAsync(TimeSpan.FromSeconds(30));

        using (var scope = slow.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
            await db.MissingFields.Where(m => m.RecordId == doomed).ExecuteDeleteAsync();
            await db.RecordContacts.Where(c => c.RecordId == doomed).ExecuteDeleteAsync();
            await db.Records.Where(r => r.Id == doomed).ExecuteDeleteAsync();
        }

        gate.Open();
        var ready = await FinishedAsync(reader, id);

        Assert.Equal(("ready", 1), (State(ready), ready["systemFiles"]!.GetValue<int>()));
        Assert.Equal(["Zz Retired Kiosk"], ready["notExported"]!.AsArray().Select(n => n!.GetValue<string>()));
        using var zip = await DownloadAsync(reader, id);
        Assert.Contains("Chosen but not exported (1)\n- Zz Retired Kiosk: deleted from VITALS after it was chosen.\n", Text(zip, "README.txt"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_job_that_fails_says_at_which_system_keeps_nothing_and_can_be_started_again()
    {
        using var failing = Host(services => services.AddSingleton<IExportRenderer>(new FailingRenderer(new InvalidOperationException("The renderer broke."))));
        var admin = await ApiSession.AdminAsync(failing);
        var id = (await StartAsync(admin, new { format = "html" })).Id();

        var failed = await FinishedAsync(admin, id);

        Assert.Equal(("failed", "system", SampleData.HarborHr), (State(failed), failed["failedBecause"]!.GetValue<string>(), failed["current"]!.GetValue<string>()));
        var files = failing.Services.GetRequiredService<BulkExportFiles>();
        Assert.False(File.Exists(files.PathOf(id)) || File.Exists(files.ScratchPathOf(id)));
        Assert.Equal(0, await ChunksAsync(failing, id));
        Assert.Equal(BulkExportEndpoints.FailedTitle, await (await admin.Client.GetAsync($"/api/v1/exports/bulk/{id}/file")).ProblemTitleAsync(HttpStatusCode.NotFound));
        var again = (await StartAsync(admin, new { format = "html" })).Id();
        Assert.Equal("failed", State(await FinishedAsync(admin, again)));
    }

    [Fact]
    public async Task A_zip_that_cannot_be_written_fails_as_storage_not_at_a_system()
    {
        using var full = Host(services => services.AddSingleton<IExportRenderer>(new FailingRenderer(new IOException("No space left on device."))));
        var reader = await ApiSession.WithRoleAsync(full, Roles.Reader);
        var id = (await StartAsync(reader, new { format = "html", systemIds = new[] { await SampleDataFactory.IdAsync(full, SampleData.HarborHr) } })).Id();

        var failed = await FinishedAsync(reader, id);

        Assert.Equal(("failed", "storage"), (State(failed), failed["failedBecause"]!.GetValue<string>()));
        Assert.Null(failed["current"]);
    }

    [Fact]
    public async Task A_zip_that_grows_past_the_largest_kept_stops_at_that_system_saying_so()
    {
        using var small = Host(_ => { }, ("Storage:MaxBulkExportBytes", "1"));
        var reader = await ApiSession.WithRoleAsync(small, Roles.Reader);
        var id = (await StartAsync(reader, new { format = "md", systemIds = new[] { await SampleDataFactory.IdAsync(small, SampleData.HarborHr), await SampleDataFactory.IdAsync(small, SampleData.SqlClus01) } })).Id();

        var failed = await FinishedAsync(reader, id);

        Assert.Equal(("failed", "size", SampleData.HarborHr), (State(failed), failed["failedBecause"]!.GetValue<string>(), failed["current"]!.GetValue<string>()));
        var files = small.Services.GetRequiredService<BulkExportFiles>();
        Assert.False(File.Exists(files.PathOf(id)) || File.Exists(files.ScratchPathOf(id)));
        Assert.Equal(0, await ChunksAsync(small, id));
    }

    [Fact]
    public async Task An_export_whose_owner_can_no_longer_sign_in_stops_before_its_first_system()
    {
        var gate = new GateRenderer();
        using var slow = Host(services => services.AddSingleton<IExportRenderer>(gate));
        var ana = await ApiSession.WithRoleAsync(slow, Roles.Reader);
        var marcus = await ApiSession.WithRoleAsync(slow, Roles.Reader);
        var harbor = await SampleDataFactory.IdAsync(slow, SampleData.HarborHr);
        var first = (await StartAsync(ana, new { format = "html", systemIds = new[] { harbor } })).Id();
        await gate.Entered.WaitAsync(TimeSpan.FromSeconds(30));
        var waiting = (await StartAsync(marcus, new { format = "html", systemIds = new[] { harbor } })).Id();

        using (var scope = slow.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<VitalsUser>>();
            var user = await users.FindByNameAsync((await marcus.Client.GetFromJsonAsync<JsonObject>("/api/v1/me"))!["userName"]!.GetValue<string>());
            user!.IsActive = false;
            await users.UpdateAsync(user);
        }

        gate.Open();
        Assert.Equal("ready", State(await FinishedAsync(ana, first)));
        await WaitAsync(async () => (await FindAsync(slow, waiting)).State == BulkExportState.Failed);
        var failed = await FindAsync(slow, waiting);
        Assert.Equal((BulkExportState.Failed, BulkExportFailure.Start, 0), (failed.State, failed.Failure, failed.SystemFiles));
    }

    [Fact]
    public async Task A_request_larger_than_a_thousand_ids_need_is_refused_before_it_is_read()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);

        var response = await reader.Client.PostAsync("/api/v1/exports/bulk", RecordApi.RawJson($$"""{"format":"pdf","padding":"{{new string('x', 70_000)}}"}"""));

        Assert.Equal(RequestLimits.TooLargeTitle(BulkExportEndpoints.MaxRequestBytes), await response.ProblemTitleAsync(HttpStatusCode.RequestEntityTooLarge));
    }

    [Fact]
    public async Task Two_downloads_at_once_each_get_the_whole_file_or_none_then_it_is_gone()
    {
        var reader = await ApiSession.WithRoleAsync(samples.Seeded, Roles.Reader);
        var id = (await StartAsync(reader, new { format = "json", systemIds = new[] { await IdAsync(SampleData.HarborHr), await IdAsync(SampleData.SqlClus01) } })).Id();
        var size = (await FinishedAsync(reader, id))["sizeBytes"]!.GetValue<long>();

        var both = await Task.WhenAll(reader.Client.GetAsync($"/api/v1/exports/bulk/{id}/file"), reader.Client.GetAsync($"/api/v1/exports/bulk/{id}/file"));

        // The second may start after the first has been sent in full and the file removed: then it is told so, never
        // sent part of a file.
        Assert.Contains(both, response => response.StatusCode == HttpStatusCode.OK);
        foreach (var response in both)
        {
            if (response.StatusCode == HttpStatusCode.OK)
            {
                Assert.Equal(size, (await response.Content.ReadAsByteArrayAsync()).LongLength);
            }
            else
            {
                Assert.Equal(BulkExportEndpoints.GoneTitle, await response.ProblemTitleAsync(HttpStatusCode.NotFound));
            }
        }

        await WaitAsync(async () => State(await JobAsync(reader, id)) == "removed");
        Assert.False(File.Exists(samples.Seeded.Services.GetRequiredService<BulkExportFiles>().PathOf(id)));
    }

    private static async Task<BulkExportJob> FindAsync(WebApplicationFactory<Program> host, Guid id)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<BulkExportQueue>().FindAsync(id))!;
    }

    private static async Task<int> ChunksAsync(WebApplicationFactory<Program> host, Guid id)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().BulkExportChunks.CountAsync(c => c.JobId == id);
    }

    private static async Task<Guid> TemplateOfAsync(WebApplicationFactory<Program> host, Guid record)
    {
        using var scope = host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().Records.Where(r => r.Id == record).Select(r => r.TemplateId).SingleAsync();
    }

    private static async Task WaitAsync(Func<Task<bool>> condition)
    {
        for (var tries = 0; tries < 100 && !await condition(); tries++)
        {
            await Task.Delay(50);
        }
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

    /// <summary>Breaks on Harbor HR with the given error: a system whose file can't be made, or a disk that is full.</summary>
    private sealed class FailingRenderer(Exception error) : IExportRenderer
    {
        public RenderedExport Render(ExportBundle bundle, ExportTheme theme) =>
            bundle.Data.Record.Name == SampleData.HarborHr ? throw error : new ExportRenderer().Render(bundle, theme);
    }
}
