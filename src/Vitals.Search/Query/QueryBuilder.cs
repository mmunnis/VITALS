using Lucene.Net.Index;
using Lucene.Net.Search;
using Vitals.Core.Search;
using Vitals.Search.Index;

namespace Vitals.Search.Query;

/// <summary>
/// Builds the Lucene query from a parsed one (sub-project 4 spec 4a, "Ranking"), from the analyzed words only, so no
/// query syntax ever reaches Lucene. For each plain word: its exact terms (a host name, an address, a KB number, a
/// thumbprint, an external id), each worth <see cref="ExactBoost"/> so an exact match ranks first; and the word in
/// each of the five text fields with its boost, plus, for words of 4 letters or more, as a prefix and with typos
/// forgiven (one edit, two from 8 letters), each expanding to at most <see cref="MaxExpansions"/> terms. A word that
/// is several words to the analyzer (<c>sqlclus01-n1</c>) is a phrase. A hit must match one or two of the words, or
/// at least half of three or more; every quoted phrase; and none of the exclusions.
/// </summary>
internal static class QueryBuilder
{
    public const float ExactBoost = 10_000f;
    public const int MaxExpansions = 50;
    public const int PartialFrom = 4;
    public const int TwoEditsFrom = 8;

    private const float PrefixWeight = 0.5f;
    private const float FuzzyWeight = 0.4f;

    /// <summary>The query, and the exact terms it looks for (to tell which hits matched one).</summary>
    public static (Lucene.Net.Search.Query Query, IReadOnlySet<string> Exact) Build(ParsedQuery parsed)
    {
        var root = new BooleanQuery();
        var exact = new HashSet<string>(StringComparer.Ordinal);
        foreach (var word in parsed.Words)
        {
            var clause = new BooleanQuery();
            foreach (var term in ExactTerms.Of(word))
            {
                exact.Add(term.Term);
                clause.Add(new ConstantScoreQuery(new TermQuery(new Term(IndexFields.Exact, term.Term))) { Boost = ExactBoost }, Occur.SHOULD);
            }

            AddText(clause, VitalsAnalyzer.Words(word), partial: true);
            root.Add(clause, Occur.SHOULD);
        }

        var words = root.Clauses.Count;
        if (words > 0)
        {
            root.MinimumNumberShouldMatch = words <= 2 ? 1 : (words + 1) / 2;
        }

        foreach (var phrase in parsed.Phrases)
        {
            var clause = new BooleanQuery();
            AddText(clause, VitalsAnalyzer.Words(phrase), partial: false);
            root.Add(clause, Occur.MUST);
        }

        foreach (var excluded in parsed.Excluded)
        {
            var clause = new BooleanQuery();
            foreach (var term in ExactTerms.Of(excluded))
            {
                clause.Add(new TermQuery(new Term(IndexFields.Exact, term.Term)), Occur.SHOULD);
            }

            AddText(clause, VitalsAnalyzer.Words(excluded), partial: false);
            root.Add(clause, Occur.MUST_NOT);
        }

        return (root, exact);
    }

    private static void AddText(BooleanQuery clause, List<string> words, bool partial)
    {
        if (words.Count == 0)
        {
            return;
        }

        foreach (var (field, boost) in IndexFields.Weighted)
        {
            if (words.Count > 1)
            {
                var phrase = new PhraseQuery { Boost = boost };
                foreach (var word in words)
                {
                    phrase.Add(new Term(field, word));
                }

                clause.Add(phrase, Occur.SHOULD);
                continue;
            }

            var term = new Term(field, words[0]);
            clause.Add(new TermQuery(term) { Boost = boost }, Occur.SHOULD);
            if (partial && words[0].Length >= PartialFrom)
            {
                clause.Add(new PrefixQuery(term) { Boost = boost * PrefixWeight, MultiTermRewriteMethod = new MultiTermQuery.TopTermsScoringBooleanQueryRewrite(MaxExpansions) }, Occur.SHOULD);
                clause.Add(new FuzzyQuery(term, words[0].Length >= TwoEditsFrom ? 2 : 1, 1, MaxExpansions, true) { Boost = boost * FuzzyWeight }, Occur.SHOULD);
            }
        }
    }
}
