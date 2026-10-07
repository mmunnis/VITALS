using Lucene.Net.Search;
using Lucene.Net.Search.Similarities;

namespace Vitals.Search.Index;

/// <summary>
/// BM25, with a field's average length taken over the documents that have the field. Lucene 4.8 divides by every
/// document in the index, and one index holds very different documents: only knowledge entries have titles, only
/// systems have system names. A knowledge entry's six-word title then looked fourteen times longer than average and
/// scored as if buried in text, so a title match lost to a short field value despite its boost.
/// </summary>
public sealed class VitalsSimilarity : BM25Similarity
{
    public static VitalsSimilarity Instance { get; } = new();

    protected override float AvgFieldLength(CollectionStatistics collectionStats)
    {
        ArgumentNullException.ThrowIfNull(collectionStats);
        return collectionStats.SumTotalTermFreq <= 0 || collectionStats.DocCount <= 0
            ? 1f
            : (float)(collectionStats.SumTotalTermFreq / (double)collectionStats.DocCount);
    }
}
