namespace Vitals.Data.Entities;

/// <summary>
/// Maximum lengths of string columns. Indexed columns stay well under SQL Server's 1,700-byte index key limit.
/// Services validate against these so a value never fails at the database.
/// </summary>
public static class ColumnLengths
{
    public const int Name = 200;
    public const int ShortDescription = 500;
    public const int Code = 100;
    public const int Label = 200;
    public const int LookupCategory = 50;
    public const int Email = 320;
    public const int UserName = 200;
    public const int Description = 2000;
    public const int Note = 4000;
    public const int Title = 300;
    public const int FileName = 255;
    public const int ContentType = 200;
    public const int Sha256 = 64;
    public const int StoragePath = 500;
    public const int FieldKey = 64;
    public const int ExpiryWatchName = 500;
    public const int IndexValue = 500;
    public const int SettingKey = 200;
    public const int CounterName = 100;
    public const int Discriminator = 20;
    public const int Enum = 32;
    public const int SecretKeyId = 64;
    public const int AuditEntityType = 50;

    /// <summary>A Guid, a setting key (up to <see cref="SettingKey"/>) or a composite key joined with '/'.</summary>
    public const int AuditEntityId = 200;

    /// <summary>Identity's login-provider and token-name key columns (IdentityOptions.Stores.MaxLengthForKeys).</summary>
    public const int IdentityKey = 128;
}
