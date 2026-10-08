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
        Name = Text.Truncate(watched.Name, ColumnLengths.ExpiryWatchName),
        ExpiresOn = watched.ExpiresOn,
    };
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
        Value = Text.Truncate(term.Value, ColumnLengths.IndexValue),
    };
}

/// <summary>Who a <see cref="RecordContactEntity"/> is to its record.</summary>
public enum RecordContactRole
{
    Owner,
    Internal,
    External,
}

/// <summary>
/// The owner and the support contacts of a record (sub-project 5 spec 3 "5a"), rebuilt on every save like the other
/// projections (spec 4.6), so the dashboard can match the signed-in account's email without reading inside JSON. The
/// owner is <see cref="Position"/> 0 and the contacts follow in the list's order from 1. <see cref="Email"/> is lower
/// case (invariant), so a match never depends on the database's collation.
/// </summary>
public sealed class RecordContactEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid RecordId { get; set; }

    /// <summary>The root system (the record itself for a system).</summary>
    public Guid SystemId { get; set; }

    public RecordContactRole Role { get; set; }

    public string? Name { get; set; }

    public string? Email { get; set; }

    public int Position { get; set; }

    /// <summary>The rows for a record: its owner (when it has a name or an email), then its support contacts.</summary>
    public static IEnumerable<RecordContactEntity> For(RecordEntity record, Guid systemId, IEnumerable<SupportContact> contacts)
    {
        var ownerName = record.OwnerName?.Trim();
        var ownerEmail = record.OwnerEmail?.Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(ownerName) || !string.IsNullOrEmpty(ownerEmail))
        {
            yield return Create(record.Id, systemId, RecordContactRole.Owner, ownerName, ownerEmail, 0);
        }

        var position = 1;
        foreach (var contact in contacts)
        {
            yield return Create(record.Id, systemId, contact.IsInternal ? RecordContactRole.Internal : RecordContactRole.External, contact.Name, contact.Email, position++);
        }
    }

    private static RecordContactEntity Create(Guid recordId, Guid systemId, RecordContactRole role, string? name, string? email, int position) => new()
    {
        RecordId = recordId,
        SystemId = systemId,
        Role = role,
        Name = string.IsNullOrEmpty(name) ? null : Text.Truncate(name, ColumnLengths.Name),
        Email = string.IsNullOrEmpty(email) ? null : Text.Truncate(email, ColumnLengths.Email),
        Position = position,
    };
}

/// <summary>
/// A required field left empty on a record (sub-project 5 spec 3 "5a": the dashboard's Incomplete panel), with its
/// label, rebuilt on every save like the other projections (spec 4.6). <see cref="Position"/> is the field's place in
/// the record's layout.
/// </summary>
public sealed class MissingFieldEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid RecordId { get; set; }

    /// <summary>The root system (the record itself for a system).</summary>
    public Guid SystemId { get; set; }

    public required string FieldKey { get; set; }

    public required string Label { get; set; }

    public int Position { get; set; }

    public static MissingFieldEntity Create(Guid recordId, Guid systemId, MissingField field, int position) => new()
    {
        RecordId = recordId,
        SystemId = systemId,
        FieldKey = field.FieldKey,
        Label = Text.Truncate(field.Label, ColumnLengths.Label),
        Position = position,
    };
}
