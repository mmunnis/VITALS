using System.Globalization;
using System.Text.Json;
using Vitals.Core.Search;

namespace Vitals.Search.Index;

/// <summary>
/// What an index was built from and how far it has applied the change feed: its document format, the shared rebuild
/// generation it was built for, and the feed cursor (the last sequence applied and the gaps still waited for). It is
/// committed with the index itself (Lucene's commit data), so the two can never disagree; an index whose last commit
/// has none (new, damaged and remade, or stopped in the middle of a rebuild) has no state, and is rebuilt.
/// </summary>
public sealed record IndexState(int Format, long Generation, long LastSequence, IReadOnlyList<FeedGap> Gaps)
{
    private const string FormatKey = "vitals.format";
    private const string GenerationKey = "vitals.generation";
    private const string LastKey = "vitals.last";
    private const string GapsKey = "vitals.gaps";

    public Dictionary<string, string> ToCommitData() => new(StringComparer.Ordinal)
    {
        [FormatKey] = Format.ToString(CultureInfo.InvariantCulture),
        [GenerationKey] = Generation.ToString(CultureInfo.InvariantCulture),
        [LastKey] = LastSequence.ToString(CultureInfo.InvariantCulture),
        [GapsKey] = JsonSerializer.Serialize(Gaps),
    };

    /// <summary>The state in a commit's data, or null when there is none or it can't be read.</summary>
    public static IndexState? From(IDictionary<string, string>? data)
    {
        if (data is null
            || !data.TryGetValue(FormatKey, out var format) || !int.TryParse(format, NumberStyles.None, CultureInfo.InvariantCulture, out var formatVersion)
            || !data.TryGetValue(GenerationKey, out var generation) || !long.TryParse(generation, NumberStyles.None, CultureInfo.InvariantCulture, out var generationNumber)
            || !data.TryGetValue(LastKey, out var last) || !long.TryParse(last, NumberStyles.None, CultureInfo.InvariantCulture, out var lastSequence)
            || !data.TryGetValue(GapsKey, out var gapsJson))
        {
            return null;
        }

        try
        {
            return new IndexState(formatVersion, generationNumber, lastSequence, JsonSerializer.Deserialize<List<FeedGap>>(gapsJson) ?? []);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
