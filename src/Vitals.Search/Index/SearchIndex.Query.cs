using Lucene.Net.Search;
using Vitals.Search.Query;

namespace Vitals.Search.Index;

public sealed partial class SearchIndex
{
    /// <summary>Best match first; equal scores in the order of their ids, the same on every server.</summary>
    private static readonly Sort BestFirst = new(SortField.FIELD_SCORE, new SortField(IndexFields.Id, SortFieldType.STRING));

    /// <summary>
    /// Searches (sub-project 4 spec 4a): a page of hits, best first, each with its reason and snippet; the total; the
    /// counts per filter value; and whether the index is being rebuilt. A query with nothing to find (empty, or only
    /// exclusions) finds nothing.
    /// </summary>
    public SearchResults Search(SearchRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var parsed = SearchQueryParser.Parse(request.Query);
        var rebuilding = Rebuilding || !IsOpen;
        if (parsed.IsEmpty)
        {
            return new SearchResults([], 0, SearchCounts.Empty, rebuilding, parsed.IgnoredWords);
        }

        var (query, exact) = QueryBuilder.Build(parsed);
        return Read(
            searcher => Search(searcher, searcher.Rewrite(query), exact, request) with { Rebuilding = rebuilding, IgnoredWords = parsed.IgnoredWords },
            new SearchResults([], 0, SearchCounts.Empty, rebuilding, parsed.IgnoredWords));
    }

    /// <summary>
    /// One search with a query already expanded (<c>searcher.Rewrite</c>: its prefixes and typos turned into the terms
    /// they match, each to at most 50), which serves the search and the snippets alike, so the expansion, the costly
    /// part, is done once a request and never against a hit's own text.
    /// </summary>
    private static SearchResults Search(IndexSearcher searcher, Lucene.Net.Search.Query expanded, IReadOnlySet<string> exact, SearchRequest request)
    {
        var ranked = TopFieldCollector.Create(BestFirst, Math.Max(1, request.Page * request.PageSize), true, true, true, true);
        var collector = new FilterCollector(request, ranked);
        searcher.Search(expanded, collector);
        var page = ranked.GetTopDocs((request.Page - 1) * request.PageSize, request.PageSize);
        var best = float.IsNaN(page.MaxScore) ? 0 : page.MaxScore;
        var hits = page.ScoreDocs
            .Select(scored =>
            {
                var document = IndexFields.FromLucene(searcher.Doc(scored.Doc));
                var (reason, snippet, isExact) = Snippets.For(document, expanded, exact);
                return new SearchHit(document, reason, snippet, isExact, Strength(scored.Score, best, isExact));
            })
            .ToList();
        return new SearchResults(hits, collector.Total, collector.Counts(), false, 0);
    }

    /// <summary>4 for an exact match or one as good as the best; then 3, 2 and 1 by quarters of the best non-exact score.</summary>
    private static int Strength(float score, float best, bool exact)
    {
        if (exact)
        {
            return 4;
        }

        var bestText = best >= Query.QueryBuilder.ExactBoost ? best - Query.QueryBuilder.ExactBoost : best;
        return bestText <= 0 ? 1 : Math.Clamp((int)Math.Ceiling(4 * score / bestText), 1, 4);
    }
}
