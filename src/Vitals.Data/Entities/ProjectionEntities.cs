using Vitals.Core.Fields;
using Vitals.Core.Records;

namespace Vitals.Data.Entities;

/// <summary>
/// A watched date, rebuilt from the record document on every save (spec 4.6).
/// (RecordId, FieldKey, ItemId) is deliberately not unique: one table row can hold two watched date columns.
/// </summary>
public sealed class ExpiryWatchEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid RecordId { get; set; }

    /// <summary>The root system (the record itself for a system).</summary>
    public Guid SystemId { get; set; }

    public required string FieldKey { get; set; }

    public Guid? ItemId { get; set; }

    public WatchKind Kind { get; set; }

    public required string Name { get; set; }

    public DateOnly ExpiresOn { get; set; }

    /// <summary>Builds a row from a projected date. Names longer than the column are truncated.</summary>
    public static ExpiryWatchEntity Create(Guid recordId, Guid systemId, WatchedDate watched) => new()
    {
        RecordId = recordId,
        SystemId = systemId,
        FieldKey = watched.FieldKey,
        ItemId = watched.ValueId,
        Kind = watched.Kind,
        Name = Truncate(watched.Name, ColumnLengths.ExpiryWatchName),
        ExpiresOn = watched.ExpiresOn,
    };

    internal static string Truncate(string value, int length) => value.Length <= length ? value : value[..length];
}

/// <summary>An exact-match term (host, IP, environment, external id), rebuilt on every save (spec 4.6).</summary>
public sealed class FieldIndexEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid RecordId { get; set; }

    public Guid SystemId { get; set; }

    public required string FieldKey { get; set; }

    public IndexTermKind TermKind { get; set; }

    /// <summary>Normalized lower-case.</summary>
    public required string Value { get; set; }

    /// <summary>Builds a row from a projected term. Core limits these values to 500 characters; longer ones are truncated.</summary>
    public static FieldIndexEntity Create(Guid recordId, Guid systemId, FieldIndexTerm term) => new()
    {
        RecordId = recordId,
        SystemId = systemId,
        FieldKey = term.FieldKey,
        TermKind = term.Kind,
        Value = ExpiryWatchEntity.Truncate(term.Value, ColumnLengths.IndexValue),
    };
}
