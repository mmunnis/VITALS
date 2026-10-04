namespace Vitals.Api.Auth;

/// <summary>
/// The three roles (spec 6). Editor implies Reader and Administrator implies Editor: the policies encode this, so a
/// user needs only the highest role they hold. Names are compared ignoring case and stored with this spelling.
/// </summary>
public static class Roles
{
    public const string Reader = "Reader";
    public const string Editor = "Editor";
    public const string Administrator = "Administrator";

    private static readonly string[] Hierarchy = [Reader, Editor, Administrator];

    /// <summary>Lowest to highest.</summary>
    public static IReadOnlyList<string> All => Hierarchy;

    /// <summary>The role's own spelling, or null when <paramref name="name"/> is not a role.</summary>
    public static string? Canonical(string? name) =>
        Hierarchy.FirstOrDefault(role => string.Equals(role, name?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Assigned roles in hierarchy order, each once, in their own spelling. Unknown names are dropped.</summary>
    public static IReadOnlyList<string> Ordered(IEnumerable<string?> assigned)
    {
        var known = assigned.Select(Canonical).OfType<string>().ToHashSet(StringComparer.Ordinal);
        return Hierarchy.Where(known.Contains).ToList();
    }

    /// <summary>Every role the assigned ones grant, lowest first: Administrator gives all three.</summary>
    public static IReadOnlyList<string> Effective(IEnumerable<string?> assigned)
    {
        var ordered = Ordered(assigned);
        return ordered.Count == 0 ? [] : Hierarchy.Take(Array.IndexOf(Hierarchy, ordered[^1]) + 1).ToList();
    }
}

/// <summary>Authorization policies (spec 6). Every /api/v1 endpoint needs at least CanRead, except the three anonymous ones.</summary>
public static class Policies
{
    public const string CanRead = "CanRead";
    public const string CanEdit = "CanEdit";
    public const string CanAdminister = "CanAdminister";
}
