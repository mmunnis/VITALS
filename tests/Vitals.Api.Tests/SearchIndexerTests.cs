using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Vitals.Api.Auth;
using Vitals.Api.Search;
using Vitals.Api.Tests.Support;
using Vitals.Core.Search;
using Vitals.Data;
using Vitals.Data.Entities;
using Vitals.Data.Search;
using Vitals.Search.Index;

namespace Vitals.Api.Tests;

/// <summary>
/// Each server's indexer (sub-project 4 spec 4 and 6): it builds its index from the database, follows the change feed,
/// rebuilds when asked or when its index can't be used, and two servers on one database end up with the same index.
/// </summary>
public class SearchIndexerTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private static async Task<IReadOnlyList<SearchDocument>> CaughtUpAsync(WebApplicationFactory<Program> host)
    {
        await host.Services.GetRequiredService<SearchIndexer>().RunOnceAsync();
        return host.Services.GetRequiredService<ISearchIndex>().Documents();
    }

    private static async Task<T> InScopeAsync<T>(WebApplicationFactory<Program> host, Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider);
    }

    [Fact]
    public async Task The_index_follows_every_save()
    {
        await using var host = factory.With();
        var templates = await host.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);
        var system = await editor.CreateSystemAsync(templates.System, "Harbor HR");

        Assert.Contains(await CaughtUpAsync(host), d => d.Id == $"record:{system.Id()}" && d.Title == "Harbor HR");

        var update = RecordApi.UpdateOf(system);
        update["name"] = "Harbor HR Cloud";
        Assert.True((await editor.Client.PutAsJsonAsync($"/api/v1/systems/{system.Id()}", update)).IsSuccessStatusCode);

        Assert.Equal("Harbor HR Cloud", Assert.Single(await CaughtUpAsync(host), d => d.Id == $"record:{system.Id()}").Title);
        var index = host.Services.GetRequiredService<ISearchIndex>();
        Assert.Equal(await InScopeAsync(host, s => s.GetRequiredService<SearchFeed>().LastSequenceAsync()), index.State!.LastSequence);
        Assert.False(index.Rebuilding);
    }

    [Fact]
    public async Task Two_servers_on_one_database_end_up_with_the_same_index()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var database = ("ConnectionStrings:Vitals", (string?)$"Data Source={Path.Combine(folder, "vitals.db")};Pooling=False");
        try
        {
            await using var first = factory.With(database);
            await using var second = factory.With(database);
            var templates = await first.ReferenceDataAsync();
            var editor = await ApiSession.WithRoleAsync(first, Roles.Editor);
            var harbor = await editor.CreateSystemAsync(templates.System, "Harbor HR");
            await editor.CreateSystemAsync(templates.System, "Riverton ERP");
            Assert.True((await editor.Client.PostAsJsonAsync($"/api/v1/records/{harbor.Id()}/knowledge-entries", new { title = "Payroll export fails", solution = "<p>Restart it.</p>" })).IsSuccessStatusCode);

            var onFirst = await CaughtUpAsync(first);
            var onSecond = await CaughtUpAsync(second);

            Assert.Equal(3, onFirst.Count);
            Assert.Equal(Json(onFirst), Json(onSecond));
            Assert.NotEqual(
                first.Services.GetRequiredService<IOptions<SearchOptions>>().Value.IndexPath,
                second.Services.GetRequiredService<IOptions<SearchOptions>>().Value.IndexPath);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task A_rebuild_asked_for_rebuilds_the_index_then_it_catches_up()
    {
        await using var host = factory.With();
        var templates = await host.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);
        await editor.CreateSystemAsync(templates.System, "Harbor HR");
        var before = await CaughtUpAsync(host);

        var generation = await InScopeAsync(host, s => s.GetRequiredService<SearchFeed>().RaiseGenerationAsync());
        await editor.CreateSystemAsync(templates.System, "Riverton ERP");

        var after = await CaughtUpAsync(host);
        Assert.Equal(generation, host.Services.GetRequiredService<ISearchIndex>().State!.Generation);
        Assert.Equal(before.Count + 1, after.Count);
        Assert.Contains(after, d => d.Title == "Riverton ERP");
    }

    [Theory]
    [InlineData("format")]
    [InlineData("trimmed")]
    [InlineData("ahead")]
    public async Task An_index_built_by_another_version_too_far_behind_or_from_another_database_is_rebuilt(string why)
    {
        await using var host = factory.With();
        var templates = await host.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);
        await editor.CreateSystemAsync(templates.System, "Harbor HR");
        var expected = Json(await CaughtUpAsync(host));
        var index = host.Services.GetRequiredService<ISearchIndex>();
        var state = index.State!;
        index.Clear();
        switch (why)
        {
            case "format":
                index.Commit(state with { Format = ISearchIndex.FormatVersion + 1 });
                break;
            case "trimmed":
                index.Commit(state);
                await InScopeAsync(host, async s =>
                {
                    var db = s.GetRequiredService<VitalsDbContext>();
                    db.Counters.Add(new CounterEntity { Name = SearchFeed.TrimmedThroughName, Value = state.LastSequence + 1 });
                    return await db.SaveChangesAsync();
                });
                break;
            default:
                index.Commit(state with { LastSequence = state.LastSequence + 1000 });
                break;
        }

        Assert.Equal(expected, Json(await CaughtUpAsync(host)));
        Assert.Equal(ISearchIndex.FormatVersion, index.State!.Format);
    }

    [Fact]
    public async Task A_damaged_index_is_rebuilt_when_vitals_starts()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var database = ("ConnectionStrings:Vitals", (string?)$"Data Source={Path.Combine(folder, "vitals.db")};Pooling=False");
        var indexPath = ("Search:IndexPath", (string?)Path.Combine(folder, "search"));
        try
        {
            string expected;
            await using (var before = factory.With(database, indexPath))
            {
                var templates = await before.ReferenceDataAsync();
                var editor = await ApiSession.WithRoleAsync(before, Roles.Editor);
                await editor.CreateSystemAsync(templates.System, "Harbor HR");
                expected = Json(await CaughtUpAsync(before));
            }

            foreach (var file in Directory.GetFiles(Path.Combine(folder, "search", SearchIndex.LuceneFolder), "segments_*"))
            {
                File.WriteAllBytes(file, [1, 2, 3, 4, 5, 6, 7, 8]);
            }

            var logs = new LogCollector();
            await using var after = factory.With(database, indexPath).WithWebHostBuilder(b => b.ConfigureLogging(l => l.AddProvider(logs)));
            Assert.Equal(expected, Json(await CaughtUpAsync(after)));
            Assert.Contains(logs.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("could not be read, so it was deleted and is being rebuilt", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task A_change_committed_after_a_later_one_is_still_applied_even_across_a_restart()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var database = ("ConnectionStrings:Vitals", (string?)$"Data Source={Path.Combine(folder, "vitals.db")};Pooling=False");
        var indexPath = ("Search:IndexPath", (string?)Path.Combine(folder, "search"));
        try
        {
            Guid harbor;
            long last;
            await using (var before = factory.With(database, indexPath))
            {
                var templates = await before.ReferenceDataAsync();
                var editor = await ApiSession.WithRoleAsync(before, Roles.Editor);
                harbor = (await editor.CreateSystemAsync(templates.System, "Harbor HR")).Id();
                var erp = (await editor.CreateSystemAsync(templates.System, "Riverton ERP")).Id();
                await CaughtUpAsync(before);
                last = before.Services.GetRequiredService<ISearchIndex>().State!.LastSequence;

                // Two saves: Harbor HR's takes number last + 1 but hasn't committed yet; Riverton ERP's, last + 2, has.
                await RenameAsync(before, harbor, "Harbor HR Cloud");
                await RenameAsync(before, erp, "Riverton ERP 2");
                await AddChangeAsync(before, last + 2, erp);

                var documents = await CaughtUpAsync(before);
                Assert.Contains(documents, d => d.Title == "Riverton ERP 2");
                Assert.Contains(documents, d => d.Title == "Harbor HR");
                Assert.Equal([new FeedGap(last + 1, last + 1, before.Services.GetRequiredService<ISearchIndex>().State!.Gaps[0].Since)], before.Services.GetRequiredService<ISearchIndex>().State!.Gaps);
            }

            await using var after = factory.With(database, indexPath);
            await AddChangeAsync(after, last + 1, harbor);

            Assert.Contains(await CaughtUpAsync(after), d => d.Title == "Harbor HR Cloud");
            Assert.Empty(after.Services.GetRequiredService<ISearchIndex>().State!.Gaps);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }

        static Task<int> RenameAsync(WebApplicationFactory<Program> host, Guid id, string name) =>
            InScopeAsync(host, s => s.GetRequiredService<VitalsDbContext>().Records.Where(r => r.Id == id).ExecuteUpdateAsync(u => u.SetProperty(r => r.Name, name)));

        static Task<int> AddChangeAsync(WebApplicationFactory<Program> host, long sequence, Guid recordId) =>
            InScopeAsync(host, async s =>
            {
                var db = s.GetRequiredService<VitalsDbContext>();
                db.SearchChanges.Add(new SearchChangeEntity { Sequence = sequence, EntityKind = SearchEntityKind.Record, EntityId = recordId, RecordId = recordId, Change = SearchChangeKind.Updated, At = DateTime.UtcNow });
                return await db.SaveChangesAsync();
            });
    }

    [Fact]
    public async Task A_feed_trimmed_empty_makes_one_rebuild_not_one_a_poll()
    {
        var logs = new LogCollector();
        await using var host = factory.With().WithWebHostBuilder(b => b.ConfigureLogging(l => l.AddProvider(logs)));
        var templates = await host.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);
        await editor.CreateSystemAsync(templates.System, "Harbor HR");
        await CaughtUpAsync(host);

        // A week without changes: every row is trimmed.
        await InScopeAsync(host, async s =>
        {
            var db = s.GetRequiredService<VitalsDbContext>();
            await db.SearchChanges.ExecuteUpdateAsync(u => u.SetProperty(c => c.At, DateTime.UtcNow.AddDays(-8)));
            return await s.GetRequiredService<SearchFeed>().TrimAsync();
        });
        var rebuildsBefore = logs.Entries.Count(e => e.Message.StartsWith("Rebuilding the search index", StringComparison.Ordinal));
        await CaughtUpAsync(host);
        await CaughtUpAsync(host);
        await CaughtUpAsync(host);

        Assert.Equal(rebuildsBefore, logs.Entries.Count(e => e.Message.StartsWith("Rebuilding the search index", StringComparison.Ordinal)));
        Assert.Contains(await CaughtUpAsync(host), d => d.Title == "Harbor HR");
    }

    [Fact]
    public async Task An_index_another_process_holds_is_opened_once_it_is_let_go()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        try
        {
            var holder = new SearchIndex(folder);
            Assert.Equal(IndexOpening.Opened, holder.Open());
            var logs = new LogCollector();
            await using var host = factory.With(("Search:IndexPath", folder)).WithWebHostBuilder(b => b.ConfigureLogging(l => l.AddProvider(logs)));
            var templates = await host.ReferenceDataAsync();
            var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);
            await editor.CreateSystemAsync(templates.System, "Harbor HR");
            var indexer = host.Services.GetRequiredService<SearchIndexer>();

            Assert.False(await indexer.RunOnceAsync());
            Assert.True(host.Services.GetRequiredService<ISearchIndex>().Rebuilding);
            Assert.Contains(logs.Entries, e => e.Level == LogLevel.Critical && e.Message.Contains("is in use by another process", StringComparison.Ordinal));

            holder.Dispose();

            Assert.True(await indexer.RunOnceAsync());
            Assert.False(host.Services.GetRequiredService<ISearchIndex>().Rebuilding);
            Assert.Contains(host.Services.GetRequiredService<ISearchIndex>().Documents(), d => d.Title == "Harbor HR");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task Changes_older_than_a_week_are_trimmed()
    {
        await using var host = factory.With();
        await InScopeAsync(host, async s =>
        {
            var db = s.GetRequiredService<VitalsDbContext>();
            db.SearchChanges.Add(new SearchChangeEntity { EntityKind = SearchEntityKind.Record, EntityId = Guid.NewGuid(), RecordId = Guid.NewGuid(), Change = SearchChangeKind.Updated, At = DateTime.UtcNow.AddDays(-8) });
            return await db.SaveChangesAsync();
        });

        host.Services.GetRequiredService<SearchIndexer>().TrimNext();
        await CaughtUpAsync(host);

        Assert.False(await InScopeAsync(host, s => s.GetRequiredService<VitalsDbContext>().SearchChanges.AnyAsync(c => c.At < DateTime.UtcNow.AddDays(-7))));
    }

    [Fact]
    public void An_index_folder_inside_the_web_root_stops_startup()
    {
        var environment = factory.Services.GetRequiredService<IWebHostEnvironment>();
        var folder = Path.Combine(environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot"), "search");
        var host = factory.With(("Search:IndexPath", folder));

        var error = Assert.Throws<InvalidOperationException>(() => host.CreateClient());

        Assert.Equal($"VITALS cannot keep its search index in {folder}: it is inside the folder VITALS serves its pages from, where anyone could fetch it. Set Search:IndexPath to a folder of its own on this server's disk, such as App_Data/search.", error.Message);
        Assert.False(Directory.Exists(folder));
    }

    [Fact]
    public void Test_hosts_keep_their_index_in_a_temporary_folder_of_their_own()
    {
        var path = factory.Services.GetRequiredService<IOptions<SearchOptions>>().Value.IndexPath;

        Assert.Contains(path, factory.IndexPaths);
        Assert.StartsWith(Path.GetTempPath(), path, StringComparison.Ordinal);
    }

    private static string Json(IEnumerable<SearchDocument> documents) =>
        JsonSerializer.Serialize(documents.OrderBy(d => d.Id, StringComparer.Ordinal));
}
