using Lucene.Net.Search;
using Vitals.Core.Search;
using Vitals.Search.Query;

namespace Vitals.Search.Index;

public sealed partial class SearchIndex
{
    /// <summary>Best match first; equal scores in the order of their ids, the same on every server.</summary>
    private static readonly Sort BestFirst = new(SortField.FIELD_SCORE, new SortField(IndexFields.Id, SortFieldType.STRING));

    /// <summary>The newest first, then best match first.</summary>
    private static readonly Sort NewestFirst = new(new SortField(IndexFields.Date, SortFieldType.INT64, true), SortField.FIELD_SCORE, new SortField(IndexFields.Id, SortFieldType.STRING));

    /// <summary>By their system's name, then best match first.</summary>
    private static readonly Sort BySystem = new(new SortField(IndexFields.SystemSort, SortFieldType.STRING), SortField.FIELD_SCORE, new SortField(IndexFields.Id, SortFieldType.STRING));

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
            searcher => Search(searcher, searcher.Rewrite(query), exact, parsed, request) with { Rebuilding = rebuilding, IgnoredWords = parsed.IgnoredWords },
            new SearchResults([], 0, SearchCounts.Empty, rebuilding, parsed.IgnoredWords));
    }

    /// <summary>
    /// One search with a query already expanded (<c>searcher.Rewrite</c>: its prefixes and typos turned into the terms
    /// they match, each to at most 50), which serves the search and the snippets alike, so the expansion, the costly
    /// part, is done once a request and never against a hit's own text.
    /// </summary>
    private static SearchResults Search(IndexSearcher searcher, Lucene.Net.Search.Query expanded, IReadOnlySet<string> exact, ParsedQuery parsed, SearchRequest request)
    {
        var sort = request.Sort switch
        {
            SearchSort.Newest => NewestFirst,
            SearchSort.System => BySystem,
            _ => BestFirst,
        };
        var ranked = TopFieldCollector.Create(sort, Math.Max(1, request.Page * request.PageSize), true, true, true, true);
        var collector = new FilterCollector(request, ranked);
        searcher.Search(expanded, collector);
        var page = ranked.GetTopDocs((request.Page - 1) * request.PageSize, request.PageSize);
        var best = float.IsNaN(page.MaxScore) ? 0 : page.MaxScore;
        var matched = TermsMatched(searcher, expanded, parsed, [.. page.ScoreDocs.Select(d => d.Doc)]);
        var hits = page.ScoreDocs
            .Select((scored, i) =>
            {
                var document = IndexFields.FromLucene(searcher.Doc(scored.Doc));
                var (reason, snippet, isExact) = Snippets.For(document, expanded, exact);
                return new SearchHit(document, reason, snippet, isExact, Strength(scored.Score, best, isExact))
                {
                    Host = HostNamed(document, document.Exact.FirstOrDefault(t => exact.Contains(t.Term))),
                    TermsMatched = matched[i],
                    TermsTotal = parsed.Words.Count + parsed.Phrases.Count,
                };
            })
            .ToList();
        return new SearchResults(hits, collector.Total, collector.Counts(), false, 0);
    }

    /// <summary>
    /// How many of the query's words and phrases each of <paramref name="docs"/> matched (the samples' "Both terms", "2 of
    /// 3 terms"): every phrase, since a hit must have them all, and each word whose own part of the expanded query (its
    /// exact terms, the word, its prefixes and typos) matches the hit. Asked only with two words or more, the one case
    /// where a hit may lack some (the words are the root's first clauses, as QueryBuilder adds them); each word's part
    /// is then read once a segment, stepping through the page's hits.
    /// </summary>
    private static int[] TermsMatched(IndexSearcher searcher, Lucene.Net.Search.Query expanded, ParsedQuery parsed, IReadOnlyList<int> docs)
    {
        var total = parsed.Words.Count + parsed.Phrases.Count;
        if (parsed.Words.Count < 2 || expanded is not BooleanQuery root || root.Clauses.Count < parsed.Words.Count)
        {
            return [.. docs.Select(_ => total)];
        }

        var matched = docs.Select(_ => parsed.Phrases.Count).ToArray();
        for (var word = 0; word < parsed.Words.Count; word++)
        {
            var weight = searcher.CreateNormalizedWeight(root.Clauses[word].Query);
            foreach (var leaf in searcher.IndexReader.Leaves)
            {
                var inLeaf = docs
                    .Select((doc, i) => (Doc: doc - leaf.DocBase, Index: i))
                    .Where(d => d.Doc >= 0 && d.Doc < leaf.Reader.MaxDoc)
                    .OrderBy(d => d.Doc)
                    .ToList();
                var scorer = inLeaf.Count == 0 ? null : weight.GetScorer(leaf, leaf.AtomicReader.LiveDocs);
                if (scorer is null)
                {
                    continue;
                }

                foreach (var (doc, index) in inLeaf)
                {
                    if (scorer.DocID < doc)
                    {
                        scorer.Advance(doc);
                    }

                    if (scorer.DocID == doc)
                    {
                        matched[index]++;
                    }
                }
            }
        }

        return matched;
    }

    /// <summary>Which of a server's or host name's names an exact host term matched, as written; null for any other match.</summary>
    internal static string? HostNamed(SearchDocument document, ExactTerm? term)
    {
        if (document.Field?.Host is not { } host || term is null || !term.Term.StartsWith(ExactTerms.HostPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var whole = ExactTerms.HostPrefix + (term.Of ?? term.Term[ExactTerms.HostPrefix.Length..]);
        return new[] { host.Name }.Concat(host.Aliases).FirstOrDefault(name => ExactTerms.Host(name).Term == whole);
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
