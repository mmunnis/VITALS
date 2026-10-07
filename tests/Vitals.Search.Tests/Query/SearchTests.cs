using Vitals.Core.Search;
using Vitals.Search.Index;
using Vitals.Search.Query;
using Vitals.Search.Tests.Support;

namespace Vitals.Search.Tests.Query;

/// <summary>
/// The rest of a search (sub-project 4 spec 4a, 5 and 6): filters and their counts, archived records left out unless
/// asked for, paging, snippets that are escaped before matches are marked, reasons, and the rebuilding flag.
/// </summary>
public sealed class SearchTests : IDisposable
{
    private readonly Estate _estate = new();

    public void Dispose() => _estate.Dispose();

    private SearchResults Search(SearchRequest request) => _estate.Index.Search(request);

    [Fact]
    public void Each_filter_value_is_counted_with_every_other_filter_but_its_own()
    {
        var results = Search(new SearchRequest { Query = "payroll", Classes = ["B"] });

        Assert.Equal([_estate.Erp.Id], results.Hits.Select(h => h.Document.Record.Id).Distinct());
        Assert.Equal(results.Hits.Count, results.Total);
        Assert.Equal([("a", 4), ("b", 1)], results.Counts.Classes.Select(c => (c.Value, c.Count)));
        Assert.Equal([("developed", 1)], results.Counts.Types.Select(c => (c.Value, c.Count)));
        Assert.Equal([("dana whitfield", 1)], results.Counts.Owners.Select(c => (c.Value, c.Count)));
        Assert.Equal(
            [("system", 0), ("component", 0), ("field", 1), ("knowledgeEntry", 0), ("attachment", 0)],
            results.Counts.Kinds.Select(c => (c.Value, c.Count)));
        Assert.Equal((1, 0), (results.Counts.Active, results.Counts.Archived));
    }

    [Fact]
    public void Filters_take_any_of_their_values_and_all_of_them_together()
    {
        var results = Search(new SearchRequest
        {
            Query = "payroll",
            Kinds = [SearchHitKind.System, SearchHitKind.KnowledgeEntry],
            Owners = ["DANA WHITFIELD"],
            Environments = ["Production"],
            Templates = [Estate.VendedTemplate],
        });

        Assert.Equal([$"record:{_estate.Harbor.Id}", _estate.Kb31.Id], results.Hits.Select(h => h.Document.Id).Order(StringComparer.Ordinal).Reverse());
        Assert.Equal([("production", 2)], results.Counts.Environments.Select(c => (c.Value, c.Count)));
        Assert.Equal([_estate.Kb31.Id], Search(new SearchRequest { Query = "payroll", Types = ["Vended"], Kinds = [SearchHitKind.KnowledgeEntry] }).Hits.Select(h => h.Document.Id));
        Assert.Empty(Search(new SearchRequest { Query = "payroll", Types = ["Developed"], Kinds = [SearchHitKind.KnowledgeEntry] }).Hits);
    }

    [Fact]
    public void Archived_records_are_left_out_unless_asked_for_and_counted_either_way()
    {
        var active = Search(new SearchRequest { Query = "peopletrack" });
        var all = Search(new SearchRequest { Query = "peopletrack", IncludeArchived = true });

        Assert.Empty(active.Hits);
        Assert.Equal((0, 1), (active.Counts.Active, active.Counts.Archived));
        Assert.Equal([$"record:{_estate.PeopleTrack.Id}"], all.Hits.Select(h => h.Document.Id));
    }

    [Fact]
    public void Results_come_a_page_at_a_time_best_first_in_the_same_order_every_time()
    {
        var all = Search(new SearchRequest { Query = "payroll", PageSize = 100 });
        var second = Search(new SearchRequest { Query = "payroll", Page = 2, PageSize = 2 });

        Assert.Equal(all.Hits.Skip(2).Take(2).Select(h => h.Document.Id), second.Hits.Select(h => h.Document.Id));
        Assert.Equal(all.Total, second.Total);
        Assert.True(all.Hits.Zip(all.Hits.Skip(1)).All(pair => pair.First.Strength >= pair.Second.Strength));
        Assert.Equal(all.Hits.Select(h => h.Document.Id), Search(new SearchRequest { Query = "payroll", PageSize = 100 }).Hits.Select(h => h.Document.Id));
    }

    [Fact]
    public void A_snippet_is_escaped_before_its_matches_are_marked()
    {
        using var index = SearchIndex.InMemory();
        var harbor = Docs.System("Harbor HR");
        index.Replace([harbor.SystemId], [Docs.Field(harbor, "notes", "Notes", "<script>alert('payroll')</script> & \"payroll\" <mark>", SearchPartKind.Long)]);
        index.Commit(new IndexState(ISearchIndex.FormatVersion, 0, 0, []));

        var hit = Assert.Single(index.Search(new SearchRequest { Query = "payroll" }).Hits);

        Assert.Equal("&lt;script&gt;alert(&#39;<mark>payroll</mark>&#39;)&lt;/script&gt; &amp; &quot;<mark>payroll</mark>&quot; &lt;mark&gt;", hit.Snippet);
        Assert.Equal("In Notes", hit.Reason);
    }

    [Fact]
    public void Owners_are_counted_ignoring_case_as_they_are_filtered()
    {
        var owners = Search(new SearchRequest { Query = "payroll" }).Counts.Owners;

        Assert.Equal(5, Assert.Single(owners).Count);
        Assert.Equal("dana whitfield", owners[0].Value.ToLowerInvariant());
    }

    [Fact]
    public void A_prefix_that_matches_thousands_of_words_in_a_hit_still_answers()
    {
        using var index = SearchIndex.InMemory();
        var harbor = Docs.System("Harbor HR");
        index.Replace([harbor.SystemId], [Docs.Page(harbor, "users.csv", 1, string.Join(' ', Enumerable.Range(0, 3000).Select(i => $"user{i:D4}")))]);
        index.Commit(new IndexState(ISearchIndex.FormatVersion, 0, 0, []));

        var hit = Assert.Single(index.Search(new SearchRequest { Query = "user" }).Hits);

        Assert.Contains("<mark>user", hit.Snippet, StringComparison.Ordinal);
    }

    [Fact]
    public void A_hit_without_a_fragment_shows_the_start_of_its_text_escaped()
    {
        using var index = SearchIndex.InMemory();
        var harbor = Docs.System("Harbor HR");
        index.Replace([harbor.SystemId], [Docs.Field(harbor, "servers", "Servers", "<b>Primary</b> & secondary", exact: ExactTerms.Ip("10.9.8.7"))]);
        index.Commit(new IndexState(ISearchIndex.FormatVersion, 0, 0, []));

        var hit = Assert.Single(index.Search(new SearchRequest { Query = "10.9.8.7" }).Hits);

        Assert.Equal(("IP address", "&lt;b&gt;Primary&lt;/b&gt; &amp; secondary"), (hit.Reason, hit.Snippet));
    }

    [Fact]
    public void A_match_deep_in_a_long_page_is_found_and_shows_the_start()
    {
        using var index = SearchIndex.InMemory();
        var harbor = Docs.System("Harbor HR");
        var text = "Start of the runbook. " + string.Concat(Enumerable.Repeat("filler ", 10_000)) + "payroll";
        index.Replace([harbor.SystemId], [Docs.Page(harbor, "runbook.pdf", 3, text)]);
        index.Commit(new IndexState(ISearchIndex.FormatVersion, 0, 0, []));

        var hit = Assert.Single(index.Search(new SearchRequest { Query = "payroll" }).Hits);

        Assert.Equal("In runbook.pdf, page 3", hit.Reason);
        Assert.StartsWith("Start of the runbook. filler", hit.Snippet, StringComparison.Ordinal);
        Assert.Equal(IndexFields.StoredTextLimit, Assert.Single(index.Documents()).Parts[0].Text.Length);
    }

    [Fact]
    public void A_hit_says_where_it_matched()
    {
        var hits = Search(new SearchRequest { Query = "escalate northwind", PageSize = 100 }).Hits;

        Assert.Equal("In runbook.pdf, page 2", Assert.Single(hits, h => h.Document.Kind == SearchHitKind.Attachment).Reason);
        Assert.Equal("Short description", Search(new SearchRequest { Query = "county staff" }).Hits[0].Reason);
    }

    [Fact]
    public void A_snippet_is_a_short_window_around_the_match()
    {
        var hit = Search(new SearchRequest { Query = "mapping" }).Hits[0];

        Assert.Contains("<mark>mapping</mark>", hit.Snippet, StringComparison.Ordinal);
        Assert.True(hit.Snippet.Length < 220, hit.Snippet);
    }

    [Fact]
    public void A_search_during_a_rebuild_answers_from_what_there_is_and_says_so()
    {
        _estate.Index.Rebuilding = true;

        var results = Search(new SearchRequest { Query = "harbor" });

        Assert.True(results.Rebuilding);
        Assert.NotEmpty(results.Hits);
    }

    [Fact]
    public void Nothing_to_find_finds_nothing_and_words_left_out_are_counted()
    {
        Assert.Equal((0, false), (Search(new SearchRequest { Query = "  " }).Total, Search(new SearchRequest()).Rebuilding));
        Assert.Empty(Search(new SearchRequest { Query = "-harbor" }).Hits);
        Assert.Equal(4, Search(new SearchRequest { Query = string.Join(' ', Enumerable.Range(1, 20).Select(i => $"w{i}")) }).IgnoredWords);
    }

    [Fact]
    public void An_index_that_is_not_open_finds_nothing_and_says_it_is_being_rebuilt()
    {
        using var closed = new SearchIndex(Path.Combine(Path.GetTempPath(), $"vitals-search-test-{Guid.CreateVersion7():N}"));

        var results = closed.Search(new SearchRequest { Query = "harbor" });

        Assert.Equal((0, true), (results.Total, results.Rebuilding));
    }
}
