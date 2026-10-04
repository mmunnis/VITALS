using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Vitals.Data.Conversions;

/// <summary>
/// Stores a list of strings as JSON array text, so no provider-specific JSON mapping is involved.
/// The text is storage, not HTML, so characters such as é, &amp; and &lt; stay readable (still valid JSON).
/// </summary>
public sealed class StringListJsonConverter() : ValueConverter<List<string>, string>(
    value => JsonSerializer.Serialize(value, StringListJson.Options),
    json => JsonSerializer.Deserialize<List<string>>(json, StringListJson.Options) ?? new List<string>());

internal static class StringListJson
{
    public static readonly JsonSerializerOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
}

/// <summary>Compares lists by content, so adding or editing an item marks the property as changed.</summary>
public sealed class StringListComparer() : ValueComparer<List<string>>(
    (a, b) => a == null ? b == null : b != null && a.SequenceEqual(b),
    list => list.Aggregate(0, (hash, item) => HashCode.Combine(hash, item == null ? 0 : StringComparer.Ordinal.GetHashCode(item))),
    list => list.ToList());
