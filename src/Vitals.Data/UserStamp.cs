using Vitals.Data.Entities;

namespace Vitals.Data;

/// <summary>
/// The acting user's name as every service writes it to CreatedBy, UpdatedBy and similar columns: trimmed and cut to
/// <see cref="ColumnLengths.UserName"/>. SQL Server rejects a longer value; SQLite would silently store it.
/// </summary>
internal static class UserStamp
{
    public const string Unknown = "Unknown user";

    public static string Name(ICurrentUser user)
    {
        var name = user.DisplayName?.Trim();
        if (string.IsNullOrEmpty(name))
        {
            return Unknown;
        }

        return name.Length <= ColumnLengths.UserName ? name : name[..ColumnLengths.UserName];
    }
}
