using System.Diagnostics;
using Vitals.Core.Search;
using Vitals.Search.Index;
using Vitals.Search.Query;
using Vitals.Search.Tests.Support;
using Xunit.Abstractions;

namespace Vitals.Search.Tests.Query;

/// <summary>Timed alone, so other tests don't share the processor.</summary>
[CollectionDefinition(nameof(PerformanceTests), DisableParallelization = true)]
public sealed class PerformanceCollection;

/// <summary>
/// The budget (sub-project 4 spec 4, "Performance"): a typical query over 500 systems, 5,000 knowledge entries and
/// their attachments answers within 50 ms. The estate is made up (words drawn from a fixed vocabulary, seeded, so every
/// run is the same) and indexed on disk as on a server. Each of eleven typical queries is warmed up once, then timed
/// 15 times; each one's median must be within the budget, for a search and for quick results. On the development
/// machine they are a few milliseconds. The worst query a reader can send (sixteen long words, a page of 100) must
/// still answer within a second.
/// </summary>
[Collection(nameof(PerformanceTests))]
public sealed class PerformanceTests(ITestOutputHelper output) : IDisposable
{
    private const int Systems = 500;
    private const int EntriesPerSystem = 10;
    private const double BudgetMilliseconds = 50;

    private static readonly string[] Queries =
    [
        "payroll export", "harbor", "sftp timeout", "KB-1234", "10.20.30.41", "certificate renewal", "restart the service",
        "hrapp0042", "timout", "\"connection reset\"", "databse -archive",
    ];

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"vitals-search-perf-{Guid.CreateVersion7():N}");

    public void Dispose()
    {
        if (Directory.Exists(_path))
        {
            Directory.Delete(_path, recursive: true);
        }
    }

    [Fact]
    public void A_typical_search_and_quick_results_answer_within_50_milliseconds()
    {
        using var index = new SearchIndex(_path);
        index.Open();
        var built = Stopwatch.StartNew();
        var random = new Random(4031);
        var words = Vocabulary(random);
        var number = 0;
        for (var s = 0; s < Systems; s++)
        {
            var system = Docs.System($"System {s:D3} {Pick(words, random)}", classCode: "abcd"[s % 4].ToString(), owner: $"Owner {s % 40}", environments: ["production"]);
            var documents = new List<SearchDocument>
            {
                Docs.Record(system, aliases: [$"S{s:D3}"], shortDescription: Text(words, random, 12)),
                Docs.Field(system, "longDescription", "Long description", Text(words, random, 120), SearchPartKind.Long),
                Docs.Field(system, "vendor", "Vendor", Text(words, random, 3)),
                Docs.Field(system, "servers", "Servers", $"hrapp{s:D4}.riverton.example", exact: [ExactTerms.Host($"hrapp{s:D4}.riverton.example"), ExactTerms.Ip($"10.20.{s / 250}.{s % 250}")]),
                Docs.Page(system, $"runbook-{s:D3}.pdf", 1, Text(words, random, 300)),
                Docs.Page(system, $"runbook-{s:D3}.pdf", 2, Text(words, random, 300)),
            };
            for (var c = 0; c < 3; c++)
            {
                var component = Docs.Component(system, $"Component {c} of {s:D3} {Pick(words, random)}");
                documents.Add(Docs.Record(component));
                documents.Add(Docs.Field(component, "schedule", "Schedule", Text(words, random, 8)));
            }

            for (var k = 0; k < EntriesPerSystem; k++)
            {
                documents.Add(Docs.Knowledge(system, ++number, Text(words, random, 7), Text(words, random, 60)));
            }

            index.Replace([system.SystemId], documents);
        }

        index.Commit(new IndexState(ISearchIndex.FormatVersion, 0, 0, []));
        output.WriteLine($"Indexed {index.Count} documents in {built.ElapsedMilliseconds} ms.");

        var searches = Time(query => index.Search(new SearchRequest { Query = query }));
        var quick = Time(query => index.Quick(query));

        foreach (var (query, timings) in searches)
        {
            output.WriteLine($"{query}: median {Median(timings):0.0} ms; quick results {Median(quick[query]):0.0} ms.");
        }

        Assert.All(searches, pair => Assert.True(Median(pair.Value) <= BudgetMilliseconds, $"{pair.Key}: a typical search took {Median(pair.Value):0.0} ms."));
        Assert.All(quick, pair => Assert.True(Median(pair.Value) <= BudgetMilliseconds, $"{pair.Key}: typical quick results took {Median(pair.Value):0.0} ms."));
        Assert.NotEmpty(index.Search(new SearchRequest { Query = "KB-1234" }).Hits);

        // The worst a reader can ask: sixteen long made-up words, each with its typos and prefixes, a page of 100.
        var worst = string.Join(' ', Enumerable.Range(0, 16).Select(_ => Pick(words, random) + "ing"));
        var watch = Stopwatch.StartNew();
        index.Search(new SearchRequest { Query = worst, PageSize = 100 });
        output.WriteLine($"The worst query took {watch.ElapsedMilliseconds} ms.");
        Assert.True(watch.ElapsedMilliseconds < 1000, $"The worst query took {watch.ElapsedMilliseconds} ms.");
    }

    /// <summary>Each query's timings: warmed up once, then timed 15 times.</summary>
    private static Dictionary<string, List<double>> Time(Func<string, object> run)
    {
        var timings = new Dictionary<string, List<double>>();
        foreach (var query in Queries)
        {
            run(query);
            timings[query] = [];
            for (var i = 0; i < 15; i++)
            {
                var watch = Stopwatch.StartNew();
                run(query);
                timings[query].Add(watch.Elapsed.TotalMilliseconds);
            }
        }

        return timings;
    }

    private static double Median(List<double> timings) => timings.Order().ElementAt(timings.Count / 2);

    private static string[] Vocabulary(Random random)
    {
        string[] common = ["payroll", "export", "harbor", "sftp", "timeout", "certificate", "renewal", "restart", "service", "connection", "reset", "database", "archive", "riverton", "northwind", "firewall", "rule", "backup", "restore", "login"];
        const string letters = "abcdefghijklmnopqrstuvwxyz";
        return [.. common, .. Enumerable.Range(0, 3000).Select(_ => new string([.. Enumerable.Range(0, random.Next(3, 11)).Select(_ => letters[random.Next(letters.Length)])]))];
    }

    private static string Pick(string[] words, Random random) => words[random.Next(words.Length)];

    private static string Text(string[] words, Random random, int count) => string.Join(' ', Enumerable.Range(0, count).Select(_ => Pick(words, random)));
}
