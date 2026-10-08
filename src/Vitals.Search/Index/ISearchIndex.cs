using Vitals.Core.Search;

namespace Vitals.Search.Index;

/// <summary>How opening an index went.</summary>
public enum IndexOpening
{
    /// <summary>The index was opened as it was (its <see cref="ISearchIndex.State"/> says what it holds).</summary>
    Opened,

    /// <summary>The index couldn't be read (damaged, or a format this Lucene can't read), so it was deleted and made again, empty.</summary>
    Reset,

    /// <summary>Another process has the index open: two servers must not share an index folder. Nothing was changed.</summary>
    Locked,
}

/// <summary>
/// The search index of one server (sub-project 4 spec 4): documents added and replaced a system at a time, cleared for
/// a rebuild, committed with the state they were built to, and searched. One writer (the indexer) and any number of
/// readers at once.
/// </summary>
public interface ISearchIndex
{
    /// <summary>
    /// The document format this build writes; an index committed with another is rebuilt. 2 (sub-project 4b): hosts'
    /// first labels are exact terms; documents keep their date, a file its size and a server its names, environment
    /// and addresses; dates and systems' names are sort keys.
    /// </summary>
    const int FormatVersion = 2;

    bool IsOpen { get; }

    /// <summary>Set while the index is being rebuilt: searches still answer, from what it holds, and say so.</summary>
    bool Rebuilding { get; set; }

    /// <summary>The state of the last commit, or null when the index has none (new, reset, or stopped mid-rebuild).</summary>
    IndexState? State { get; }

    /// <summary>How many documents searches see.</summary>
    int Count { get; }

    /// <summary>Deletes every document of <paramref name="systemIds"/>, then adds <paramref name="documents"/> (which must belong to them).</summary>
    void Replace(IReadOnlyCollection<Guid> systemIds, IEnumerable<SearchDocument> documents);

    /// <summary>Deletes every document, to rebuild.</summary>
    void Clear();

    /// <summary>Makes what was written so far visible to searches without committing it (a rebuild in progress).</summary>
    void Refresh();

    /// <summary>Commits what was written, with <paramref name="state"/>; null marks the commit as not a finished index (a rebuild in progress).</summary>
    void Commit(IndexState? state);

    /// <summary>
    /// Merges away the documents replaced since the last merge, so they stop counting in the statistics ranking uses
    /// (two servers that applied the same changes in different ways then rank alike again).
    /// </summary>
    void MergeDeletes();

    /// <summary>Every document searches see, in no particular order.</summary>
    IReadOnlyList<SearchDocument> Documents();

    /// <summary>A page of hits for a search, with its counts; see <see cref="SearchIndex.Search"/>.</summary>
    Query.SearchResults Search(Query.SearchRequest request);

    /// <summary>The top bar's quick results; see <see cref="SearchIndex.Quick"/>.</summary>
    Query.QuickResults Quick(string? query);
}
