using System.Globalization;

namespace Vitals.Api.Search;

/// <summary>
/// Search (sub-project 4): where this server keeps its index, how often its indexer polls the change feed, and how
/// much it reads at a time. Each server has an index of its own on local disk; they converge from the change feed.
/// </summary>
public sealed class SearchOptions
{
    public const string Section = "Search";

    /// <summary>A folder of this server's own, on local disk, never inside the web root. Relative to the content root, as the database is.</summary>
    public string IndexPath { get; set; } = "App_Data/search";

    /// <summary>How often the indexer polls the change feed (spec 4: "every second or so").</summary>
    public double PollSeconds { get; set; } = 1;

    /// <summary>The most change feed rows applied at a time.</summary>
    public int BatchSize { get; set; } = 500;

    /// <summary>How many systems a rebuild reads at a time.</summary>
    public int RebuildBatchSize { get; set; } = 25;

    /// <summary>What is wrong with these settings, if anything.</summary>
    public IReadOnlyList<string> Problems()
    {
        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(IndexPath))
        {
            problems.Add($"{Section}:IndexPath must name a folder.");
        }

        if (PollSeconds is < 0.1 or > 60)
        {
            problems.Add($"{Section}:PollSeconds must be from 0.1 to 60.");
        }

        if (BatchSize is < 1 or > 10_000)
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{Section}:BatchSize must be from 1 to {10_000:N0}."));
        }

        if (RebuildBatchSize is < 1 or > 1_000)
        {
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"{Section}:RebuildBatchSize must be from 1 to {1_000:N0}."));
        }

        return problems;
    }
}
