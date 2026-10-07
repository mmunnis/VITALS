using Lucene.Net.Index;
using Lucene.Net.Search;
using Lucene.Net.Util;
using Vitals.Core.Search;
using Vitals.Search.Index;

namespace Vitals.Search.Query;

/// <summary>
/// Collects a search's hits through its filters and counts every filter's values as it goes, from doc values (no
/// stored field is read): a hit that passes every filter goes to the ranked collector and the total; each dimension's
/// values are counted over the hits that pass every other filter (spec 4a, "counts per filter value"). Archived hits
/// are a filter of their own, so they are counted even when they aren't shown.
/// </summary>
internal sealed class FilterCollector : ICollector
{
    private const int KindDimension = 0;
    private const int EnvironmentDimension = 5;
    private const int ArchivedDimension = 6;

    private static readonly string[] Fields =
        [IndexFields.Kind, IndexFields.Type, IndexFields.Class, IndexFields.Template, IndexFields.Owner, IndexFields.Environment, IndexFields.Archived];

    private readonly ICollector _ranked;
    private readonly HashSet<string>?[] _wanted;
    // Owners are counted ignoring case, as they are filtered, under the first spelling met.
    private readonly Dictionary<string, int>[] _counts = [.. Fields.Select(f => new Dictionary<string, int>(f == IndexFields.Owner ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal))];
    private readonly SortedDocValues?[] _values = new SortedDocValues?[Fields.Length];
    private readonly bool[]?[] _accepted = new bool[]?[Fields.Length];
    private readonly int[][] _ordCounts = new int[Fields.Length][];
    private SortedSetDocValues? _environments;

    public FilterCollector(SearchRequest request, ICollector ranked)
    {
        _ranked = ranked;
        _wanted =
        [
            Wanted(request.Kinds.Select(IndexFields.KindName), StringComparer.Ordinal),
            Wanted(request.Types.Select(t => t.Trim().ToLowerInvariant()), StringComparer.Ordinal),
            Wanted(request.Classes.Select(c => c.Trim().ToLowerInvariant()), StringComparer.Ordinal),
            Wanted(request.Templates.Select(t => t.ToString()), StringComparer.Ordinal),
            Wanted(request.Owners.Select(o => o.Trim()), StringComparer.OrdinalIgnoreCase),
            Wanted(request.Environments.Select(e => e.Trim().ToLowerInvariant()), StringComparer.Ordinal),
            request.IncludeArchived ? null : new HashSet<string>(["false"], StringComparer.Ordinal),
        ];
    }

    /// <summary>Hits that passed every filter.</summary>
    public int Total { get; private set; }

    public bool AcceptsDocsOutOfOrder => _ranked.AcceptsDocsOutOfOrder;

    public void SetScorer(Scorer scorer) => _ranked.SetScorer(scorer);

    public void SetNextReader(AtomicReaderContext context)
    {
        Fold();
        var reader = context.AtomicReader;
        for (var d = 0; d < Fields.Length; d++)
        {
            if (d == EnvironmentDimension)
            {
                _environments = reader.GetSortedSetDocValues(Fields[d]);
                var count = (int)(_environments?.ValueCount ?? 0);
                _ordCounts[d] = new int[count];
                _accepted[d] = Accepted(d, count, ord =>
                {
                    var term = new BytesRef();
                    _environments!.LookupOrd(ord, term);
                    return term.Utf8ToString();
                });
                continue;
            }

            var values = _values[d] = reader.GetSortedDocValues(Fields[d]);
            var valueCount = values?.ValueCount ?? 0;
            _ordCounts[d] = new int[valueCount];
            _accepted[d] = Accepted(d, valueCount, ord =>
            {
                var term = new BytesRef();
                values!.LookupOrd((int)ord, term);
                return term.Utf8ToString();
            });
        }

        _ranked.SetNextReader(context);
    }

    public void Collect(int doc)
    {
        Span<int> ords = stackalloc int[Fields.Length];
        Span<bool> pass = stackalloc bool[Fields.Length];
        var failures = 0;
        for (var d = 0; d < Fields.Length; d++)
        {
            if (d == EnvironmentDimension)
            {
                pass[d] = _wanted[d] is null || EnvironmentAccepted(doc);
            }
            else
            {
                ords[d] = _values[d]?.GetOrd(doc) ?? -1;
                pass[d] = _wanted[d] is null || (ords[d] >= 0 && _accepted[d]![ords[d]]);
            }

            if (!pass[d])
            {
                failures++;
            }
        }

        if (failures == 0)
        {
            Total++;
            _ranked.Collect(doc);
        }

        if (failures > 1)
        {
            return;
        }

        for (var d = 0; d < Fields.Length; d++)
        {
            if (failures == 1 && pass[d])
            {
                continue;
            }

            if (d == EnvironmentDimension)
            {
                if (_environments is { } environments)
                {
                    environments.SetDocument(doc);
                    for (var ord = environments.NextOrd(); ord != SortedSetDocValues.NO_MORE_ORDS; ord = environments.NextOrd())
                    {
                        _ordCounts[d][ord]++;
                    }
                }
            }
            else if (ords[d] >= 0)
            {
                _ordCounts[d][ords[d]]++;
            }
        }
    }

    /// <summary>The counts, once every segment has been collected.</summary>
    public SearchCounts Counts()
    {
        Fold();
        var kinds = Enum.GetValues<SearchHitKind>()
            .Select(k => new SearchCount(IndexFields.KindName(k), _counts[KindDimension].GetValueOrDefault(IndexFields.KindName(k))))
            .ToList();
        return new SearchCounts(
            kinds,
            Ordered(1),
            Ordered(2),
            Ordered(3),
            Ordered(4),
            Ordered(EnvironmentDimension),
            _counts[ArchivedDimension].GetValueOrDefault("false"),
            _counts[ArchivedDimension].GetValueOrDefault("true"));
    }

    private bool EnvironmentAccepted(int doc)
    {
        if (_environments is not { } environments)
        {
            return false;
        }

        environments.SetDocument(doc);
        for (var ord = environments.NextOrd(); ord != SortedSetDocValues.NO_MORE_ORDS; ord = environments.NextOrd())
        {
            if (_accepted[EnvironmentDimension]![ord])
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>For a filtered dimension, which of this segment's values it accepts.</summary>
    private bool[]? Accepted(int dimension, long valueCount, Func<long, string> valueOf)
    {
        if (_wanted[dimension] is not { } wanted)
        {
            return null;
        }

        var accepted = new bool[valueCount];
        for (long ord = 0; ord < valueCount; ord++)
        {
            accepted[ord] = wanted.Contains(valueOf(ord));
        }

        return accepted;
    }

    /// <summary>Adds the segment's counts to the totals by value.</summary>
    private void Fold()
    {
        for (var d = 0; d < Fields.Length; d++)
        {
            if (_ordCounts[d] is not { } counts)
            {
                continue;
            }

            for (var ord = 0; ord < counts.Length; ord++)
            {
                if (counts[ord] == 0)
                {
                    continue;
                }

                var term = new BytesRef();
                if (d == EnvironmentDimension)
                {
                    _environments!.LookupOrd(ord, term);
                }
                else
                {
                    _values[d]!.LookupOrd(ord, term);
                }

                var value = term.Utf8ToString();
                _counts[d][value] = _counts[d].GetValueOrDefault(value) + counts[ord];
            }

            _ordCounts[d] = [];
        }
    }

    private List<SearchCount> Ordered(int dimension) =>
        [.. _counts[dimension].OrderByDescending(c => c.Value).ThenBy(c => c.Key, StringComparer.OrdinalIgnoreCase).Select(c => new SearchCount(c.Key, c.Value))];

    private static HashSet<string>? Wanted(IEnumerable<string> values, StringComparer comparer)
    {
        var set = new HashSet<string>(values.Where(v => v.Length > 0), comparer);
        return set.Count == 0 ? null : set;
    }
}
