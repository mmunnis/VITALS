using Lucene.Net.Index;
using Lucene.Net.Search;
using Vitals.Core.Search;
using Vitals.Search.Query;

namespace Vitals.Search.Index;

public sealed partial class SearchIndex
{
    /// <summary>How many of each group the quick results show (spec 4a: "up to 3 matches per group").</summary>
    public const int QuickPerGroup = 3;

    /// <summary>
    /// The quick results for the top bar's box: the best few systems and components, knowledge entries and attachments
    /// for the query, as a search finds them; and, for a one-word query, the field values with a host name or address
    /// starting with it (the whole name first), each with the host it matched. It also counts every hit (each kind's
    /// count, which the kind filter leaves out of its own counting, summed) and each group's.
    /// </summary>
    public QuickResults Quick(string? query)
    {
        var parsed = SearchQueryParser.Parse(query);
        var rebuilding = Rebuilding || !IsOpen;
        if (parsed.IsEmpty)
        {
            return QuickResults.Empty(rebuilding);
        }

        var (built, exact) = QueryBuilder.Build(parsed);
        return Read(
            searcher =>
            {
                // Expanded once for the three groups.
                var expanded = searcher.Rewrite(built);
                SearchResults Group(params SearchHitKind[] kinds) =>
                    Search(searcher, expanded, exact, parsed, new SearchRequest { Kinds = kinds, PageSize = QuickPerGroup });

                var records = Group(SearchHitKind.System, SearchHitKind.Component);
                var knowledge = Group(SearchHitKind.KnowledgeEntry);
                var attachments = Group(SearchHitKind.Attachment);
                return new QuickResults(
                    records.Hits,
                    knowledge.Hits,
                    parsed is { Words.Count: 1, Phrases.Count: 0 } ? Hosts(searcher, parsed.Words[0].Trim().ToLowerInvariant()) : [],
                    attachments.Hits,
                    rebuilding,
                    records.Counts.Kinds.Sum(c => c.Count),
                    records.Total,
                    knowledge.Total,
                    attachments.Total);
            },
            QuickResults.Empty(rebuilding));
    }

    /// <summary>
    /// Field values whose host names or addresses start with <paramref name="start"/>, active records only, each with the
    /// whole host it matched (a first label stands for its whole name); a whole name or first label typed in full is an
    /// exact match.
    /// </summary>
    private static IReadOnlyList<QuickHost> Hosts(IndexSearcher searcher, string start)
    {
        var query = new BooleanQuery();
        foreach (var kind in new[] { "host:", "ip:" })
        {
            query.Add(new ConstantScoreQuery(new TermQuery(new Term(IndexFields.Exact, kind + start))) { Boost = 2 }, Occur.SHOULD);
            query.Add(new ConstantScoreQuery(new PrefixQuery(new Term(IndexFields.Exact, kind + start))) { Boost = 1 }, Occur.SHOULD);
        }

        var request = new SearchRequest { Kinds = [SearchHitKind.Field], PageSize = QuickPerGroup };
        var ranked = TopFieldCollector.Create(BestFirst, QuickPerGroup, true, true, true, true);
        searcher.Search(query, new FilterCollector(request, ranked));
        return [.. ranked.GetTopDocs().ScoreDocs.Select(scored =>
        {
            var document = IndexFields.FromLucene(searcher.Doc(scored.Doc));
            var term = document.Exact
                .Where(t => t.Term.StartsWith("host:" + start, StringComparison.Ordinal) || t.Term.StartsWith("ip:" + start, StringComparison.Ordinal))
                .OrderBy(t => t.Term.Length)
                .First();
            var value = term.Term[(term.Term.IndexOf(':', StringComparison.Ordinal) + 1)..];
            var host = term.Of ?? value;
            var escape = Snippets.HtmlEscape.Instance;
            var snippet = $"<mark>{escape.EncodeText(host[..start.Length])}</mark>{escape.EncodeText(host[start.Length..])}";
            return new QuickHost(new SearchHit(document, term.Reason, snippet, value.Length == start.Length, 4) { Host = HostNamed(document, term) }, host);
        })];
    }
}
