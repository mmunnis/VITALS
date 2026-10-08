using Vitals.Core.Search;

namespace Vitals.Search.Query;

/// <summary>
/// A search (sub-project 4 spec 4a, "Search API"): the query, the filters (any of a filter's values; every filter
/// given), whether archived records count, and the page. Archived records are left out unless asked for.
/// </summary>
public sealed record SearchRequest
{
    public const int MaxPageSize = 100;

    /// <summary>How deep results can be paged.</summary>
    public const int MaxResults = 1000;

    public string? Query { get; init; }

    public IReadOnlyCollection<SearchHitKind> Kinds { get; init; } = [];

    /// <summary>System type codes, any case.</summary>
    public IReadOnlyCollection<string> Types { get; init; } = [];

    /// <summary>System class codes, any case; a component has its system's class.</summary>
    public IReadOnlyCollection<string> Classes { get; init; } = [];

    public IReadOnlyCollection<Guid> Templates { get; init; } = [];

    /// <summary>Owners' names, any case.</summary>
    public IReadOnlyCollection<string> Owners { get; init; } = [];

    /// <summary>Environment codes, any case.</summary>
    public IReadOnlyCollection<string> Environments { get; init; } = [];

    public bool IncludeArchived { get; init; }

    public SearchSort Sort { get; init; } = SearchSort.Best;

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 25;
}

/// <summary>
/// How results are ordered (sub-project 4 spec section 9): best match first (exact matches first, then by score), the
/// newest first (by <see cref="SearchDocument.Date"/>), or by their system's name; the last two best match first among
/// equals.
/// </summary>
public enum SearchSort
{
    Best,
    Newest,
    System,
}

/// <summary>
/// One hit: the document, the reason it ranked ("Alias", "Host name", "KB title", "In Servers", "In runbook.pdf, page
/// 3"), a snippet of HTML-escaped text with the matches in <c>&lt;mark&gt;</c>, whether an exact term matched, and how
/// strong the match is next to the best one, from 1 to 4.
/// </summary>
public sealed record SearchHit(SearchDocument Document, string Reason, string Snippet, bool Exact, int Strength)
{
    /// <summary>
    /// For an exact match on a server's or host name's host: which of its names matched, as written (the server's own
    /// name, or one of its DNS aliases). Null for any other hit.
    /// </summary>
    public string? Host { get; init; }

    /// <summary>How many of the query's words and phrases the hit matched (every phrase, and each word it has), of <see cref="TermsTotal"/>.</summary>
    public int TermsMatched { get; init; } = 1;

    /// <summary>How many words and phrases the query looks for.</summary>
    public int TermsTotal { get; init; } = 1;
}

/// <summary>How many hits have a filter's value.</summary>
public sealed record SearchCount(string Value, int Count);

/// <summary>
/// The hits for each value of each filter (spec 4a: "counts per filter value"): each counted with the query and every
/// other filter applied, but not its own, so choosing a second value shows what it would add. Archived hits are
/// counted whether or not they are shown.
/// </summary>
public sealed record SearchCounts(
    IReadOnlyList<SearchCount> Kinds,
    IReadOnlyList<SearchCount> Types,
    IReadOnlyList<SearchCount> Classes,
    IReadOnlyList<SearchCount> Templates,
    IReadOnlyList<SearchCount> Owners,
    IReadOnlyList<SearchCount> Environments,
    int Active,
    int Archived)
{
    public static SearchCounts Empty { get; } = new([], [], [], [], [], [], 0, 0);
}

/// <summary>A page of hits, the total, the counts, and whether the index was being rebuilt (so the results may be incomplete).</summary>
public sealed record SearchResults(IReadOnlyList<SearchHit> Hits, int Total, SearchCounts Counts, bool Rebuilding, int IgnoredWords);

/// <summary>A host name or address found by the start of a word, with the host it matched.</summary>
public sealed record QuickHost(SearchHit Hit, string Host);

/// <summary>
/// The top bar's quick results (sub-project 4 spec 4a, <c>GET search/quick</c>): at most a few of each group, archived
/// records left out: systems and components, knowledge entries, hosts (host names and addresses that start with a
/// one-word query), and attachments. With them, how many hits the query has (what the Search page would show) and how
/// many each group has, for "See all 27 results" and "3 of 5".
/// </summary>
public sealed record QuickResults(
    IReadOnlyList<SearchHit> Records,
    IReadOnlyList<SearchHit> Knowledge,
    IReadOnlyList<QuickHost> Hosts,
    IReadOnlyList<SearchHit> Attachments,
    bool Rebuilding,
    int Total,
    int RecordsTotal,
    int KnowledgeTotal,
    int AttachmentsTotal)
{
    public static QuickResults Empty(bool rebuilding) => new([], [], [], [], rebuilding, 0, 0, 0, 0);
}
