namespace Vitals.Data.Entities;

/// <summary>One administrator-editable code in a lookup category (spec 4.5).</summary>
public sealed class LookupValueEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public required string Category { get; set; }

    public required string Code { get; set; }

    public required string Label { get; set; }

    public int SortOrder { get; set; }

    /// <summary>Inactive codes stay valid on existing values but are not offered for new ones.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>System classes only.</summary>
    public int? ReviewCycleDays { get; set; }

    /// <summary>Link types only: how the link reads from the other record ("Required by" for "Depends on").</summary>
    public string? InverseLabel { get; set; }
}

/// <summary>An app-wide setting. Keys starting with "Seed:" are internal.</summary>
public sealed class AppSettingEntity
{
    public required string Key { get; set; }

    /// <summary>JSON text.</summary>
    public required string Value { get; set; }
}

/// <summary>
/// A portable replacement for database sequences, also used as a version number: "Lookup:{Category}" for each lookup
/// category and "Settings" for the settings. <see cref="Value"/> is a concurrency token, so two saves that read the
/// same version cannot both succeed.
/// </summary>
public sealed class CounterEntity
{
    public required string Name { get; set; }

    public long Value { get; set; }
}
