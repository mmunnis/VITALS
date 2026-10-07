using System.Text;
using Lucene.Net.Search;
using Lucene.Net.Search.Highlight;
using Vitals.Core.Search;
using Vitals.Search.Index;

namespace Vitals.Search.Query;

/// <summary>
/// A hit's snippet and the reason it ranked (sub-project 4 spec 4a and 5). The document's parts are tried in their
/// order (a name before an alias, a title before the text); the first with a match gives the reason ("Alias", "In
/// Servers") and the snippet: its best fragment of about <see cref="Length"/> characters, every character of the text
/// HTML-escaped and only then each match wrapped in <c>&lt;mark&gt;</c>, so no stored text ever becomes markup. An
/// exact term that matched gives its own reason ("Host name"). A hit with no fragment (or a match past the first
/// <see cref="IndexFields.StoredTextLimit"/> characters of a long part, which is all a document keeps for showing)
/// shows the start of its first part, escaped.
/// </summary>
internal static class Snippets
{
    public const int Length = 180;

    private static readonly SimpleHTMLFormatter Marks = new("<mark>", "</mark>");

    /// <summary>
    /// The reason and snippet of one hit. <paramref name="query"/> must be the search's query rewritten (its prefixes and
    /// typos expanded to the terms it matched), so highlighting never expands them again against the hit's own text,
    /// which has no cap on how many terms a prefix finds. A part the highlighter can't read is skipped.
    /// </summary>
    public static (string Reason, string Snippet, bool Exact) For(SearchDocument document, Lucene.Net.Search.Query query, IReadOnlySet<string> exactTerms)
    {
        var exact = document.Exact.FirstOrDefault(t => exactTerms.Contains(t.Term));
        foreach (var part in document.Parts)
        {
            var field = IndexFields.FieldOf(part.Kind);
            var scorer = new QueryScorer(query, field) { ExpandMultiTermQuery = false };
            var highlighter = new Highlighter(Marks, HtmlEscape.Instance, scorer)
            {
                TextFragmenter = new SimpleSpanFragmenter(scorer, Length),
                MaxDocCharsToAnalyze = IndexFields.StoredTextLimit,
            };
            string? fragment;
            try
            {
                fragment = highlighter.GetBestFragment(VitalsAnalyzer.Instance, field, Collapse(part.Text));
            }
            catch (Exception ex) when (ex is BooleanQuery.TooManyClausesException or InvalidTokenOffsetsException or InvalidOperationException)
            {
                fragment = null;
            }

            if (fragment is { Length: > 0 })
            {
                return (exact?.Reason ?? part.Reason, fragment.Trim(), exact is not null);
            }
        }

        var first = document.Parts.FirstOrDefault();
        var start = first is null ? string.Empty : Collapse(first.Text);
        return (exact?.Reason ?? first?.Reason ?? string.Empty, HtmlEscape.Instance.EncodeText(start.Length > Length ? start[..Length] : start), exact is not null);
    }

    /// <summary>White space of any kind and length, a single space.</summary>
    private static string Collapse(string text)
    {
        var collapsed = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (!char.IsWhiteSpace(c))
            {
                collapsed.Append(c);
            }
            else if (collapsed.Length > 0 && collapsed[^1] != ' ')
            {
                collapsed.Append(' ');
            }
        }

        return collapsed.ToString().TrimEnd();
    }

    /// <summary>Escapes the five characters that matter in HTML text and attributes, and nothing else.</summary>
    internal sealed class HtmlEscape : IEncoder
    {
        public static HtmlEscape Instance { get; } = new();

        public string EncodeText(string originalText)
        {
            var escaped = new StringBuilder(originalText.Length);
            foreach (var c in originalText)
            {
                escaped.Append(c switch
                {
                    '&' => "&amp;",
                    '<' => "&lt;",
                    '>' => "&gt;",
                    '"' => "&quot;",
                    '\'' => "&#39;",
                    _ => c.ToString(),
                });
            }

            return escaped.ToString();
        }
    }
}
