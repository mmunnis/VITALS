using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Vitals.Api.Auth;
using Vitals.Api.Search;
using Vitals.Api.Tests.Support;
using Vitals.Search.Index;

namespace Vitals.Api.Tests;

/// <summary>
/// Search on real servers (sub-project 4 spec 4, 5 and 6): two servers on one database answer the same, a rebuild asked
/// on one is done by every one, a damaged index is rebuilt when VITALS starts, and a secret value never reaches the
/// index or a result.
/// </summary>
public class SearchServerTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private const string SecretValue = "S3cretValue-Never-Indexed-7731";

    private static readonly string[] Queries = ["harbor", "payroll", "sftp timeout", "KB-0001", "hrapp01.riverton.example", "\"export fails\"", "payrol -harbor"];

    private static async Task CatchUpAsync(params WebApplicationFactory<Program>[] hosts)
    {
        foreach (var host in hosts)
        {
            await host.Services.GetRequiredService<SearchIndexer>().RunOnceAsync();
        }
    }

    /// <summary>Harbor HR with a server, its payroll export feed with a stored secret value, and KB-0001 on the feed.</summary>
    private static async Task<ApiSession> EstateAsync(WebApplicationFactory<Program> host)
    {
        var templates = await host.ReferenceDataAsync();
        var editor = await ApiSession.WithRoleAsync(host, Roles.Editor);
        var harbor = RecordApi.NewSystem(templates.System, "Harbor HR");
        harbor["values"] = JsonNode.Parse("""{ "environments": [ { "host": "hrapp01.riverton.example", "ips": ["10.20.30.41"], "environment": "Production" } ] }""");
        var system = await (await editor.Client.PostAsJsonAsync("/api/v1/systems", harbor)).JsonAsync();
        var sftp = Guid.CreateVersion7();
        var feed = new JsonObject
        {
            ["name"] = "Payroll export feed",
            ["templateId"] = templates.Component,
            ["values"] = new JsonObject { ["secrets"] = new JsonArray(new JsonObject { ["id"] = sftp, ["name"] = "svc_harbor_sftp", ["location"] = "kv/apps/harbor/sftp" }) },
            ["extraFields"] = new JsonArray(new JsonObject { ["key"] = "secrets", ["section"] = "job", ["label"] = "Secrets", ["type"] = "list", ["settings"] = new JsonObject { ["itemType"] = "secret" } }),
        };
        var component = await (await editor.Client.PostAsJsonAsync($"/api/v1/systems/{system.Id()}/components", feed)).JsonAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await editor.Client.PutAsJsonAsync($"/api/v1/records/{component.Id()}/secrets/secrets/{sftp}", new { value = SecretValue })).StatusCode);
        Assert.True((await editor.Client.PostAsJsonAsync($"/api/v1/records/{component.Id()}/knowledge-entries", new { title = "Payroll export fails with SFTP timeout", solution = "<p>Restore the firewall rule.</p>" })).IsSuccessStatusCode);
        return await ApiSession.WithRoleAsync(host, Roles.Reader);
    }

    /// <summary>What a search answers that must be the same on every server: the total, the hits (as a set: equal scores may tie differently), the counts.</summary>
    private static async Task<string> AnswerAsync(ApiSession reader, string query)
    {
        var response = (await reader.Client.GetFromJsonAsync<JsonObject>($"/api/v1/search?q={Uri.EscapeDataString(query)}&pageSize=100"))!;
        var hits = response["hits"]!.AsArray().Select(h => $"{h!["id"]} {h["reason"]} {h["snippet"]}").Order(StringComparer.Ordinal);
        return $"{response["total"]} | {string.Join(" | ", hits)} | {response["counts"]!.ToJsonString()}";
    }

    /// <summary>The quick results for "hrapp" but how long the server took, which is each server's own.</summary>
    private static async Task<string> QuickAsync(ApiSession reader)
    {
        var quick = (await reader.Client.GetFromJsonAsync<JsonObject>("/api/v1/search/quick?q=hrapp"))!;
        quick.Remove("tookMs");
        return quick.ToJsonString();
    }

    [Fact]
    public async Task Two_servers_on_one_database_give_the_same_answers()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var database = ("ConnectionStrings:Vitals", (string?)$"Data Source={Path.Combine(folder, "vitals.db")};Pooling=False");
        try
        {
            await using var first = factory.With(database);
            await using var second = factory.With(database);
            var onFirst = await EstateAsync(first);
            var onSecond = await ApiSession.WithRoleAsync(second, Roles.Reader);
            await CatchUpAsync(first, second);

            foreach (var query in Queries)
            {
                Assert.Equal(await AnswerAsync(onFirst, query), await AnswerAsync(onSecond, query));
            }

            Assert.Equal(await QuickAsync(onFirst), await QuickAsync(onSecond));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task A_rebuild_asked_for_on_one_server_is_done_by_every_server()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var database = ("ConnectionStrings:Vitals", (string?)$"Data Source={Path.Combine(folder, "vitals.db")};Pooling=False");
        try
        {
            await using var first = factory.With(database);
            await using var second = factory.With(database);
            var reader = await EstateAsync(first);
            await CatchUpAsync(first, second);
            var before = await AnswerAsync(reader, "payroll");
            var admin = await ApiSession.AdminAsync(second);

            Assert.Equal(HttpStatusCode.Accepted, (await admin.Client.PostAsync("/api/v1/search/rebuild", null)).StatusCode);
            await CatchUpAsync(first, second);

            Assert.All(new[] { first, second }, host => Assert.Equal(1, host.Services.GetRequiredService<ISearchIndex>().State!.Generation));
            Assert.Equal(before, await AnswerAsync(reader, "payroll"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task A_damaged_index_is_rebuilt_when_vitals_starts_and_finds_everything_again()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var settings = new (string, string?)[]
        {
            ("ConnectionStrings:Vitals", $"Data Source={Path.Combine(folder, "vitals.db")};Pooling=False"),
            ("Search:IndexPath", Path.Combine(folder, "search")),
        };
        try
        {
            var answers = new List<string>();
            await using (var before = factory.With(settings))
            {
                var reader = await EstateAsync(before);
                await CatchUpAsync(before);
                foreach (var query in Queries)
                {
                    answers.Add(await AnswerAsync(reader, query));
                }
            }

            foreach (var file in Directory.GetFiles(Path.Combine(folder, "search", SearchIndex.LuceneFolder)))
            {
                File.WriteAllBytes(file, [0xDE, 0xAD, 0xBE, 0xEF]);
            }

            await using var after = factory.With(settings);
            var again = await ApiSession.WithRoleAsync(after, Roles.Reader);
            await CatchUpAsync(after);

            Assert.Equal(answers, await Task.WhenAll(Queries.Select(q => AnswerAsync(again, q))));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task A_secret_value_is_in_no_index_field_and_no_result()
    {
        var logs = new LogCollector();
        await using var host = factory.With().WithWebHostBuilder(b => b.ConfigureLogging(l => l.AddProvider(logs)));
        var reader = await EstateAsync(host);
        await CatchUpAsync(host);
        var index = host.Services.GetRequiredService<SearchIndex>();

        var words = new[] { SecretValue, "S3cretValue", "7731", "Never-Indexed" };
        foreach (var word in words)
        {
            Assert.Equal(0, (await reader.Client.GetFromJsonAsync<JsonObject>($"/api/v1/search?q={Uri.EscapeDataString(word)}&archived=true"))!["total"]!.GetValue<int>());
            Assert.Empty((await reader.Client.GetFromJsonAsync<JsonObject>($"/api/v1/search/quick?q={Uri.EscapeDataString(word)}"))!["records"]!.AsArray());
        }

        Assert.DoesNotContain(index.Terms(), term => term.Contains("s3cretvalue", StringComparison.OrdinalIgnoreCase) || term.EndsWith(":7731", StringComparison.Ordinal));
        Assert.DoesNotContain(SecretValue, JsonSerializer.Serialize(index.Documents()), StringComparison.Ordinal);
        Assert.Contains(index.Documents(), d => d.Title == "svc_harbor_sftp");
        Assert.DoesNotContain(logs.Entries, e => e.Message.Contains(SecretValue, StringComparison.Ordinal));
    }
}
