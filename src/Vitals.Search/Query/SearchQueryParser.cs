using System.Text;

namespace Vitals.Search.Query;

/// <summary>
/// A query as typed, taken apart (sub-project 4 spec 4a, "Query syntax"): plain words, quoted phrases, and words or
/// phrases after a minus, which are left out. Nothing else in it means anything: there are no field prefixes,
/// operators, wildcards, fuzziness marks or regular expressions, and their characters are just characters of the words.
/// </summary>
/// <param name="Words">Plain words, as typed (each may also be an exact term: a host name, an address, a KB number, a thumbprint).</param>
/// <param name="Phrases">Quoted phrases, which a hit must contain.</param>
/// <param name="Excluded">Words and phrases after a minus, which a hit must not contain.</param>
/// <param name="IgnoredWords">How many words and phrases past <see cref="SearchQueryParser.MaxTerms"/> were left out.</param>
public sealed record ParsedQuery(IReadOnlyList<string> Words, IReadOnlyList<string> Phrases, IReadOnlyList<string> Excluded, int IgnoredWords)
{
    public static ParsedQuery Empty { get; } = new([], [], [], 0);

    /// <summary>True when nothing in it can find anything (only exclusions, or nothing at all).</summary>
    public bool IsEmpty => Words.Count == 0 && Phrases.Count == 0;
}

public static class SearchQueryParser
{
    /// <summary>The longest query (spec 5: "capped at 200 characters").</summary>
    public const int MaxLength = 200;

    /// <summary>The most words and phrases a query uses (spec 5: "limits on the number of terms"); the rest are left out.</summary>
    public const int MaxTerms = 16;

    /// <summary>Takes a query apart. A query longer than <see cref="MaxLength"/> must have been refused before.</summary>
    public static ParsedQuery Parse(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return ParsedQuery.Empty;
        }

        if (query.Length > MaxLength)
        {
            throw new ArgumentException($"A query may be at most {MaxLength} characters.", nameof(query));
        }

        var words = new List<string>();
        var phrases = new List<string>();
        var excluded = new List<string>();
        var ignored = 0;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var i = 0;
        while (i < query.Length)
        {
            if (char.IsWhiteSpace(query[i]))
            {
                i++;
                continue;
            }

            var negated = query[i] == '-' && i + 1 < query.Length && !char.IsWhiteSpace(query[i + 1]);
            if (negated)
            {
                i++;
            }

            string term;
            bool quoted;
            if (query[i] == '"')
            {
                var end = query.IndexOf('"', i + 1);
                term = end < 0 ? query[(i + 1)..] : query[(i + 1)..end];
                i = end < 0 ? query.Length : end + 1;
                quoted = true;
            }
            else
            {
                var start = i;
                while (i < query.Length && !char.IsWhiteSpace(query[i]) && query[i] != '"')
                {
                    i++;
                }

                term = query[start..i];
                quoted = false;
            }

            term = Collapse(term);
            if (term.Length == 0 || (!quoted && term == "-") || !seen.Add((negated ? "-" : quoted ? "\"" : string.Empty) + term))
            {
                continue;
            }

            if (words.Count + phrases.Count + excluded.Count >= MaxTerms)
            {
                ignored++;
                continue;
            }

            (negated ? excluded : quoted ? phrases : words).Add(term);
        }

        return new ParsedQuery(words, phrases, excluded, ignored);
    }

    /// <summary>Trims and turns runs of white space into one space.</summary>
    private static string Collapse(string text)
    {
        var collapsed = new StringBuilder(text.Length);
        foreach (var c in text.Trim())
        {
            if (!char.IsWhiteSpace(c) || (collapsed.Length > 0 && collapsed[^1] != ' '))
            {
                collapsed.Append(char.IsWhiteSpace(c) ? ' ' : c);
            }
        }

        return collapsed.ToString();
    }
}
