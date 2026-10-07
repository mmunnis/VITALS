using Lucene.Net.Index;
using Lucene.Net.Search;
using Lucene.Net.Store;
using Lucene.Net.Util;
using Vitals.Core.Search;
using LuceneDirectory = Lucene.Net.Store.Directory;

namespace Vitals.Search.Index;

/// <summary>
/// The Lucene.NET index in a folder of its own on the server's disk (<c>Search:IndexPath</c>, the index itself in its
/// <c>lucene</c> folder, which is the only thing ever deleted). Scored with BM25 (<see cref="VitalsSimilarity"/>). <see cref="Open"/> must be called
/// before anything else; until it succeeds the index is empty and searches say it is being rebuilt. Closing it drops
/// whatever wasn't committed: the indexer commits after each batch, with the state that batch reached.
/// </summary>
public sealed partial class SearchIndex : ISearchIndex, IDisposable
{
    public const string LuceneFolder = "lucene";

    private static readonly IDictionary<string, string> Unfinished = new Dictionary<string, string>(StringComparer.Ordinal) { ["vitals.unfinished"] = "true" };

    private readonly Func<LuceneDirectory> _directory;
    private readonly string? _folder;
    private readonly object _gate = new();
    private LuceneDirectory? _open;
    private IndexWriter? _writer;
    private SearcherManager? _searchers;

    /// <summary>An index under <paramref name="indexPath"/> (in its <see cref="LuceneFolder"/> folder).</summary>
    public SearchIndex(string indexPath)
    {
        _folder = Path.Combine(indexPath, LuceneFolder);
        _directory = () => FSDirectory.Open(new DirectoryInfo(_folder));
    }

    private SearchIndex(Func<LuceneDirectory> directory) => _directory = directory;

    /// <summary>An index in memory, for tests.</summary>
    public static SearchIndex InMemory()
    {
        var directory = new RAMDirectory();
        var index = new SearchIndex(() => directory);
        index.Open();
        return index;
    }

    public bool IsOpen => _searchers is not null;

    public bool Rebuilding { get; set; }

    public IndexState? State { get; private set; }

    public int Count => Read(searcher => searcher.IndexReader.NumDocs, 0);

    /// <summary>
    /// Opens the index, creating it when there is none; an index already open stays as it is. An index that can't be
    /// read is deleted and made again (<see cref="IndexOpening.Reset"/>); one another process holds is left alone
    /// (<see cref="IndexOpening.Locked"/>).
    /// </summary>
    public IndexOpening Open()
    {
        lock (_gate)
        {
            if (IsOpen)
            {
                return IndexOpening.Opened;
            }

            try
            {
                OpenCore();
                return IndexOpening.Opened;
            }
            catch (LockObtainFailedException)
            {
                Close(rollback: true);
                return IndexOpening.Locked;
            }
            catch (Exception) when (_folder is not null)
            {
                Close(rollback: true);
                if (System.IO.Directory.Exists(_folder))
                {
                    System.IO.Directory.Delete(_folder, recursive: true);
                }

                OpenCore();
                return IndexOpening.Reset;
            }
        }
    }

    public void Replace(IReadOnlyCollection<Guid> systemIds, IEnumerable<SearchDocument> documents)
    {
        var writer = Writer();
        foreach (var id in systemIds)
        {
            writer.DeleteDocuments(new Term(IndexFields.System, id.ToString()));
        }

        foreach (var document in documents)
        {
            writer.AddDocument(IndexFields.ToLucene(document));
        }
    }

    public void Clear() => Writer().DeleteAll();

    public void Refresh() => _searchers?.MaybeRefreshBlocking();

    public void Commit(IndexState? state)
    {
        var writer = Writer();
        writer.SetCommitData(state?.ToCommitData() ?? Unfinished);
        writer.Commit();
        State = state;
        _searchers!.MaybeRefreshBlocking();
    }

    public void MergeDeletes()
    {
        var writer = Writer();
        writer.ForceMergeDeletes();
        writer.Commit();
        _searchers!.MaybeRefreshBlocking();
    }

    public IReadOnlyList<SearchDocument> Documents() => Read(
        searcher =>
        {
            var documents = new List<SearchDocument>();
            var reader = searcher.IndexReader;
            var live = MultiFields.GetLiveDocs(reader);
            for (var i = 0; i < reader.MaxDoc; i++)
            {
                if (live is null || live.Get(i))
                {
                    documents.Add(IndexFields.FromLucene(reader.Document(i)));
                }
            }

            return (IReadOnlyList<SearchDocument>)documents;
        },
        []);

    /// <summary>Every word and term in every field of the index (the secret-value test reads them all).</summary>
    internal IReadOnlyList<string> Terms() => Read(
        searcher =>
        {
            var terms = new List<string>();
            var fields = MultiFields.GetFields(searcher.IndexReader);
            foreach (var field in fields ?? Enumerable.Empty<string>())
            {
                var termsEnum = fields!.GetTerms(field).GetEnumerator();
                while (termsEnum.MoveNext())
                {
                    terms.Add($"{field}:{termsEnum.Term.Utf8ToString()}");
                }
            }

            return (IReadOnlyList<string>)terms;
        },
        []);

    public void Dispose()
    {
        lock (_gate)
        {
            Close(rollback: true);
        }
    }

    /// <summary>Runs <paramref name="read"/> with a searcher; <paramref name="closed"/> when the index isn't open.</summary>
    private T Read<T>(Func<IndexSearcher, T> read, T closed)
    {
        if (_searchers is not { } searchers)
        {
            return closed;
        }

        var searcher = searchers.Acquire();
        try
        {
            return read(searcher);
        }
        finally
        {
            searchers.Release(searcher);
        }
    }

    private IndexWriter Writer() => _writer ?? throw new InvalidOperationException("The search index isn't open.");

    private void OpenCore()
    {
        _open = _directory();
        var config = new IndexWriterConfig(LuceneVersion.LUCENE_48, VitalsAnalyzer.Instance)
        {
            OpenMode = OpenMode.CREATE_OR_APPEND,
            Similarity = VitalsSimilarity.Instance,
        };
        _writer = new IndexWriter(_open, config);
        State = IndexState.From(_writer.CommitData);
        _searchers = new SearcherManager(_writer, true, new Bm25Searchers());

        // Read something, so an index that opens but can't be read is found now rather than by the first search.
        Read(searcher => searcher.Search(new MatchAllDocsQuery(), 1).ScoreDocs.Select(d => searcher.Doc(d.Doc).Get(IndexFields.Stored)).ToList(), []);
    }

    private void Close(bool rollback)
    {
        _searchers?.Dispose();
        _searchers = null;
        if (_writer is { } writer)
        {
            if (rollback)
            {
                writer.Rollback();
            }
            else
            {
                writer.Dispose();
            }
        }

        _writer = null;
        if (_folder is not null)
        {
            _open?.Dispose();
        }

        _open = null;
        State = null;
    }

    private sealed class Bm25Searchers : SearcherFactory
    {
        public override IndexSearcher NewSearcher(IndexReader reader) => new(reader) { Similarity = VitalsSimilarity.Instance };
    }
}
