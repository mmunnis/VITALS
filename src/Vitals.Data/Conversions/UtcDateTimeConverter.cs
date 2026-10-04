using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Vitals.Data.Conversions;

/// <summary>
/// Timestamps are UTC. Local values are converted on write, and every value read back is marked
/// <see cref="DateTimeKind.Utc"/> (SQLite returns <see cref="DateTimeKind.Unspecified"/>).
/// </summary>
public sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    value => value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : value,
    value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
