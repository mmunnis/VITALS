using Vitals.Core.Search;
using Vitals.Search.Index;
using Vitals.Search.Query;
using Vitals.Search.Tests.Support;

namespace Vitals.Search.Tests.Query;

/// <summary>
/// What the search screens show of a hit beyond 4a (sub-project 4 spec section 9): results sorted by best match, newest
/// or system name; how many of the query's terms each hit matched; which of a server's names a hit on a host matched;
/// and a document's date and a file's size, kept in the index.
/// </summary>
public sealed class HitDetailTests : IDisposable
{
    private static readonly DateTime Monday = new(2026, 10, 5, 9, 0, 0, DateTimeKind.Utc);

    private readonly SearchIndex _index = SearchIndex.InMemory();
    private readonly SearchDocument _server;

    public HitDetailTests()
    {
        var zephyr = Docs.System("Zephyr Payroll");
        var atlas = Docs.System("Atlas Timekeeping");
        _server = Docs.Field(atlas, "environments", "Servers", "atlas-p01.corp.example", exact: [.. ExactTerms.Hosts("atlas-p01.corp.example"), .. ExactTerms.Hosts("payroll-p09.corp.example"), ExactTerms.Ip("10.1.2.3")]) with
        {
            Title = "atlas-p01.corp.example",
            Field = new SearchFieldInfo("environments", "Servers", "Environments", "server", Guid.CreateVersion7(), "atlas-p01.corp.example", new SearchHostInfo("atlas-p01.corp.example", ["payroll-p09.corp.example"], "Production", ["10.1.2.3", "10.1.2.4"])),
            Date = Monday.AddDays(-30),
        };
        var page = Docs.Page(atlas, "atlas-runbook.pdf", 2, "Payroll cutover steps");
        _index.Replace(
            [zephyr.SystemId, atlas.SystemId],
            [
                Docs.Record(zephyr, shortDescription: "Payroll for seasonal staff") with { Date = Monday.AddDays(-10) },
                Docs.Knowledge(zephyr, 7, "Payroll export stops at midnight", "Restart the export job.") with { Date = Monday },
                Docs.Record(atlas, shortDescription: "Time entry that feeds payroll") with { Date = Monday.AddDays(-1) },
                _server,
                page with { Date = Monday.AddDays(-5), Attachment = page.Attachment! with { SizeBytes = 655_360 } },
            ]);
        _index.Commit(new IndexState(ISearchIndex.FormatVersion, 0, 0, []));
    }

    public void Dispose() => _index.Dispose();

    private IReadOnlyList<SearchHit> Hits(string query, SearchSort sort = SearchSort.Best) =>
        _index.Search(new SearchRequest { Query = query, Sort = sort }).Hits;

    [Fact]
    public void Results_are_sorted_by_best_match_newest_or_system_name()
    {
        string Titles(SearchSort sort) => string.Join(" | ", Hits("payroll", sort).Select(h => h.Document.Title));

        Assert.Equal("Zephyr Payroll | Payroll export stops at midnight | Atlas Timekeeping | atlas-runbook.pdf", Titles(SearchSort.Best));
        Assert.Equal("Payroll export stops at midnight | Atlas Timekeeping | atlas-runbook.pdf | Zephyr Payroll", Titles(SearchSort.Newest));
        Assert.Equal("Atlas Timekeeping | atlas-runbook.pdf | Zephyr Payroll | Payroll export stops at midnight", Titles(SearchSort.System));
        Assert.Equal(
            Hits("payroll", SearchSort.Newest).Skip(2).Select(h => h.Document.Id),
            _index.Search(new SearchRequest { Query = "payroll", Sort = SearchSort.Newest, Page = 2, PageSize = 2 }).Hits.Select(h => h.Document.Id));
    }

    [Fact]
    public void Each_hit_says_how_many_of_the_querys_terms_it_matched()
    {
        (int, int) Terms(SearchHit hit) => (hit.TermsMatched, hit.TermsTotal);
        var two = Hits("payroll export");
        var three = Hits("payroll export cutover");

        Assert.Equal((2, 2), Terms(two.Single(h => h.Document.Kind == SearchHitKind.KnowledgeEntry)));
        Assert.Equal((1, 2), Terms(two.Single(h => h.Document.Title == "Zephyr Payroll")));
        Assert.Equal((2, 3), Terms(three.Single(h => h.Document.Kind == SearchHitKind.Attachment)));
        Assert.Equal((2, 3), Terms(three.Single(h => h.Document.Kind == SearchHitKind.KnowledgeEntry)));
        Assert.All(Hits("payroll"), h => Assert.Equal((1, 1), Terms(h)));
        Assert.All(Hits("\"export stops\" midnight"), h => Assert.Equal((2, 2), Terms(h)));
    }

    [Theory]
    [InlineData("atlas-p01", "atlas-p01.corp.example")]
    [InlineData("PAYROLL-P09.corp.example", "payroll-p09.corp.example")]
    [InlineData("payroll-p09", "payroll-p09.corp.example")]
    public void A_hit_on_a_server_says_which_of_its_names_matched(string query, string host)
    {
        var hit = Hits(query)[0];

        Assert.Equal((_server.Id, true, host), (hit.Document.Id, hit.Exact, hit.Host));
    }

    [Fact]
    public void An_address_names_no_host_and_the_quick_results_name_the_host_found()
    {
        var byAddress = Hits("10.1.2.3")[0];
        var found = Assert.Single(_index.Quick("payroll-p").Hosts);

        Assert.Equal((_server.Id, null), (byAddress.Document.Id, byAddress.Host));
        Assert.Equal(("payroll-p09.corp.example", "payroll-p09.corp.example"), (found.Host, found.Hit.Host));
    }

    [Fact]
    public void A_hit_keeps_its_date_its_files_size_and_its_servers_names_environment_and_addresses()
    {
        var page = Hits("cutover")[0].Document;
        var host = Hits("atlas-p01")[0].Document.Field!.Host!;

        Assert.Equal((Monday.AddDays(-5), DateTimeKind.Utc, 655_360L), (page.Date, page.Date.Kind, page.Attachment!.SizeBytes));
        Assert.Equal(
            ("atlas-p01.corp.example", "payroll-p09.corp.example", "Production", "10.1.2.3, 10.1.2.4"),
            (host.Name, string.Join(", ", host.Aliases), host.Environment, string.Join(", ", host.Addresses)));
    }
}
