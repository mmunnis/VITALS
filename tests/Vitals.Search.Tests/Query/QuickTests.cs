using Vitals.Core.Search;
using Vitals.Search.Query;
using Vitals.Search.Tests.Support;

namespace Vitals.Search.Tests.Query;

/// <summary>The top bar's quick results (sub-project 4 spec 4a, <c>GET search/quick</c>): a few of each group, hosts by their start.</summary>
public sealed class QuickTests : IDisposable
{
    private readonly Estate _estate = new();

    public void Dispose() => _estate.Dispose();

    [Fact]
    public void A_query_finds_a_few_records_knowledge_entries_and_attachments()
    {
        var quick = _estate.Index.Quick("payroll");

        Assert.Equal($"record:{_estate.Feed.Id}", quick.Records[0].Document.Id);
        Assert.True(quick.Records.Count <= 3);
        Assert.Equal([_estate.Kb31.Id], quick.Knowledge.Select(h => h.Document.Id));
        Assert.Empty(quick.Attachments);
        Assert.Empty(quick.Hosts);
        Assert.DoesNotContain(quick.Records, h => h.Document.Record.IsArchived);
    }

    [Fact]
    public void Quick_results_count_every_hit_and_each_group()
    {
        var quick = _estate.Index.Quick("payroll");
        var search = _estate.Index.Search(new SearchRequest { Query = "payroll" });

        int Of(params SearchHitKind[] kinds) => _estate.Index.Search(new SearchRequest { Query = "payroll", Kinds = kinds }).Total;

        Assert.Equal(search.Total, quick.Total);
        Assert.Equal(
            (Of(SearchHitKind.System, SearchHitKind.Component), Of(SearchHitKind.KnowledgeEntry), Of(SearchHitKind.Attachment)),
            (quick.RecordsTotal, quick.KnowledgeTotal, quick.AttachmentsTotal));
        Assert.Equal((2, 1, 0), (quick.RecordsTotal, quick.KnowledgeTotal, quick.AttachmentsTotal));
        Assert.True(quick.Total > quick.RecordsTotal + quick.KnowledgeTotal);
        Assert.Equal((0, 0, 0, 0), (QuickResults.Empty(false).Total, QuickResults.Empty(false).RecordsTotal, QuickResults.Empty(false).KnowledgeTotal, QuickResults.Empty(false).AttachmentsTotal));
    }

    [Fact]
    public void A_group_counts_past_the_three_it_shows()
    {
        using var index = Vitals.Search.Index.SearchIndex.InMemory();
        var systems = Enumerable.Range(1, 5).Select(i => Docs.System($"Payroll {i}")).ToList();
        index.Replace([.. systems.Select(s => s.SystemId)], systems.Select(s => Docs.Record(s)));
        index.Commit(new Vitals.Search.Index.IndexState(Vitals.Search.Index.ISearchIndex.FormatVersion, 0, 0, []));

        var quick = index.Quick("payroll");

        Assert.Equal((3, 5, 5), (quick.Records.Count, quick.RecordsTotal, quick.Total));
    }

    [Fact]
    public void Each_group_shows_at_most_three()
    {
        using var index = Vitals.Search.Index.SearchIndex.InMemory();
        var systems = Enumerable.Range(1, 5).Select(i => Docs.System($"Payroll {i}")).ToList();
        index.Replace([.. systems.Select(s => s.SystemId)], systems.Select(s => Docs.Record(s)));
        index.Commit(new Vitals.Search.Index.IndexState(Vitals.Search.Index.ISearchIndex.FormatVersion, 0, 0, []));

        Assert.Equal(3, index.Quick("payroll").Records.Count);
    }

    [Theory]
    [InlineData("sqlcl", "sqlclus01-n1.riverton.example", "Host name", "<mark>sqlcl</mark>us01-n1.riverton.example")]
    [InlineData("SQLCLUS01-N1.riverton.example", "sqlclus01-n1.riverton.example", "Host name", "<mark>sqlclus01-n1.riverton.example</mark>")]
    [InlineData("sqlclus01-n", "sqlclus01-n1.riverton.example", "Host name", "<mark>sqlclus01-n</mark>1.riverton.example")]
    [InlineData("10.20", "10.20.30.41", "IP address", "<mark>10.20</mark>.30.41")]
    public void A_host_name_or_address_is_found_by_its_start(string query, string host, string reason, string snippet)
    {
        var found = Assert.Single(_estate.Index.Quick(query).Hosts);

        Assert.Equal((_estate.Server.Id, host, reason, snippet), (found.Hit.Document.Id, found.Host, found.Hit.Reason, found.Hit.Snippet));
    }

    [Theory]
    [InlineData("sqlclus01-n1.riverton.example")]
    [InlineData("SQLCLUS01-N1")]
    public void A_whole_host_name_or_its_first_label_is_an_exact_match(string query)
    {
        var found = Assert.Single(_estate.Index.Quick(query).Hosts);

        Assert.Equal(("sqlclus01-n1.riverton.example", true, 4), (found.Host, found.Hit.Exact, found.Hit.Strength));
        Assert.StartsWith("<mark>sqlclus01-n1", found.Hit.Snippet, StringComparison.Ordinal);
    }

    [Fact]
    public void Hosts_are_looked_for_only_with_one_word()
    {
        Assert.Empty(_estate.Index.Quick("sqlcl riverton").Hosts);
        Assert.Empty(_estate.Index.Quick("\"sqlcl\"").Hosts);
    }

    [Fact]
    public void Nothing_to_find_finds_nothing_and_a_rebuild_is_said()
    {
        _estate.Index.Rebuilding = true;

        var quick = _estate.Index.Quick(" ");

        Assert.True(quick.Rebuilding);
        Assert.Empty(quick.Records);
    }
}
