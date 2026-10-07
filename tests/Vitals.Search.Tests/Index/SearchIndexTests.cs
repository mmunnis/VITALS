using System.Text.Json;
using Vitals.Core.Search;
using Vitals.Search.Index;
using Vitals.Search.Tests.Support;

namespace Vitals.Search.Tests.Index;

/// <summary>The index on disk (sub-project 4 spec 4): replaced a system at a time, its state committed with it, and remade when it can't be read.</summary>
public sealed class SearchIndexTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"vitals-search-test-{Guid.CreateVersion7():N}");

    public void Dispose()
    {
        if (Directory.Exists(_path))
        {
            Directory.Delete(_path, recursive: true);
        }
    }

    private static readonly IndexState Built = new(ISearchIndex.FormatVersion, 3, 42, [new FeedGap(40, 41, new DateTime(2026, 10, 7, 9, 0, 0, DateTimeKind.Utc))]);

    [Fact]
    public void Replacing_a_system_replaces_only_its_documents()
    {
        using var index = SearchIndex.InMemory();
        var harbor = Docs.System("Harbor HR");
        var erp = Docs.System("Riverton ERP");
        index.Replace([harbor.SystemId, erp.SystemId], [Docs.Record(harbor), Docs.Field(harbor, "vendor", "Vendor", "Northwind"), Docs.Record(erp)]);
        index.Commit(Built);

        index.Replace([harbor.SystemId], [Docs.Record(harbor with { Name = "Harbor HR Cloud" })]);
        index.Commit(Built);

        Assert.Equal(["Harbor HR Cloud", "Riverton ERP"], index.Documents().Select(d => d.Record.Name).Order());
    }

    [Fact]
    public void Replaced_documents_can_be_merged_away_and_the_state_stays()
    {
        using var index = SearchIndex.InMemory();
        var harbor = Docs.System("Harbor HR");
        for (var i = 0; i < 5; i++)
        {
            index.Replace([harbor.SystemId], [Docs.Record(harbor), Docs.Field(harbor, "vendor", "Vendor", $"Northwind {i}")]);
            index.Commit(Built);
        }

        index.MergeDeletes();

        Assert.Equal(2, index.Count);
        Assert.Equal(Built.LastSequence, index.State!.LastSequence);
    }

    [Fact]
    public void Documents_are_kept_whole()
    {
        using var index = SearchIndex.InMemory();
        var harbor = Docs.System("Harbor HR", owner: "Dana Whitfield", environments: ["production"]);
        var document = Docs.Field(harbor, "servers", "Servers", "hrapp01.riverton.example", exact: ExactTerms.Host("hrapp01.riverton.example"));

        index.Replace([harbor.SystemId], [document]);
        index.Commit(Built);

        Assert.Equal(JsonSerializer.Serialize(document), JsonSerializer.Serialize(Assert.Single(index.Documents())));
    }

    [Fact]
    public void Clearing_and_refreshing_show_a_rebuild_as_it_goes_and_its_commits_have_no_state()
    {
        using var index = SearchIndex.InMemory();
        var harbor = Docs.System("Harbor HR");
        index.Replace([harbor.SystemId], [Docs.Record(harbor)]);
        index.Commit(Built);

        index.Clear();
        index.Refresh();
        Assert.Equal(0, index.Count);
        index.Replace([harbor.SystemId], [Docs.Record(harbor)]);
        index.Refresh();
        Assert.Equal(1, index.Count);
        index.Commit(null);

        Assert.Null(index.State);
    }

    [Fact]
    public void The_state_is_committed_with_the_index_and_read_back_when_it_opens()
    {
        var harbor = Docs.System("Harbor HR");
        using (var index = new SearchIndex(_path))
        {
            Assert.Equal(IndexOpening.Opened, index.Open());
            Assert.Null(index.State);
            index.Replace([harbor.SystemId], [Docs.Record(harbor)]);
            index.Commit(Built);

            // Not committed: dropped when the index closes.
            index.Replace([harbor.SystemId], []);
        }

        using var reopened = new SearchIndex(_path);
        Assert.Equal(IndexOpening.Opened, reopened.Open());
        var state = reopened.State!;
        Assert.Equal((Built.Format, Built.Generation, Built.LastSequence), (state.Format, state.Generation, state.LastSequence));
        Assert.Equal(Built.Gaps, state.Gaps);
        Assert.Equal(1, reopened.Count);
    }

    [Fact]
    public void An_index_that_cannot_be_read_is_made_again_empty_and_nothing_beside_it_is_touched()
    {
        var harbor = Docs.System("Harbor HR");
        using (var index = new SearchIndex(_path))
        {
            index.Open();
            index.Replace([harbor.SystemId], [Docs.Record(harbor)]);
            index.Commit(Built);
        }

        File.WriteAllText(Path.Combine(_path, "keep.txt"), "not the index's");
        foreach (var file in Directory.GetFiles(Path.Combine(_path, SearchIndex.LuceneFolder), "segments_*"))
        {
            File.WriteAllBytes(file, [1, 2, 3, 4, 5, 6, 7, 8]);
        }

        using var damaged = new SearchIndex(_path);
        Assert.Equal(IndexOpening.Reset, damaged.Open());

        Assert.True(damaged.IsOpen);
        Assert.Equal((0, (IndexState?)null), (damaged.Count, damaged.State));
        Assert.True(File.Exists(Path.Combine(_path, "keep.txt")));
    }

    [Fact]
    public void An_index_another_process_holds_is_left_alone()
    {
        var harbor = Docs.System("Harbor HR");
        using var first = new SearchIndex(_path);
        first.Open();
        first.Replace([harbor.SystemId], [Docs.Record(harbor)]);
        first.Commit(Built);

        using var second = new SearchIndex(_path);
        Assert.Equal(IndexOpening.Locked, second.Open());

        Assert.False(second.IsOpen);
        Assert.Equal(0, second.Count);
        Assert.Equal(1, first.Count);
    }

    [Fact]
    public void Text_becomes_lower_case_words_of_letters_and_digits_without_accents()
    {
        Assert.Equal(
            ["sqlclus01", "n1", "riverton", "example", "cafe", "svc", "harbor", "sftp", "10", "20", "30", "41"],
            VitalsAnalyzer.Words("SQLCLUS01-N1.riverton.example Café svc_harbor_sftp 10.20.30.41"));
    }
}
