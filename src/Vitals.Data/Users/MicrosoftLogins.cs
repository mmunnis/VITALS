namespace Vitals.Data.Users;

/// <summary>
/// How a link to Microsoft is kept (the SSO spec, 3.1): one row in Identity's external logins (<c>AspNetUserLogins</c>)
/// with <see cref="Provider"/>, the person's Entra object ID with its tenant as the key (<see cref="Key"/>), and the
/// email Microsoft gave when it was linked as the display name.
/// </summary>
public static class MicrosoftLogins
{
    public const string Provider = "Microsoft";

    /// <summary>"{tenant ID}/{object ID}", in lower case.</summary>
    public static string Key(string tenantId, string objectId) => $"{tenantId}/{objectId}".ToLowerInvariant();

    /// <summary>The object ID in a key made by <see cref="Key"/>.</summary>
    public static string ObjectIdOf(string key) => key[(key.IndexOf('/', StringComparison.Ordinal) + 1)..];
}
