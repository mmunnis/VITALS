using System.Text.Json;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Vitals.Data.Conversions;

/// <summary>Stores a list of strings as JSON array text, so no provider-specific JSON mapping is involved.</summary>
public sealed class StringListJsonConverter() : ValueConverter<List<string>, string>(
    value => JsonSerializer.Serialize(value, (JsonSerializerOptions?)null),
    json => JsonSerializer.Deserialize<List<string>>(json, (JsonSerializerOptions?)null) ?? new List<string>());

/// <summary>Compares lists by content, so adding or editing an item marks the property as changed.</summary>
public sealed class StringListComparer() : ValueComparer<List<string>>(
    (a, b) => a == null ? b == null : b != null && a.SequenceEqual(b),
    list => list.Aggregate(0, (hash, item) => HashCode.Combine(hash, StringComparer.Ordinal.GetHashCode(item))),
    list => list.ToList());
