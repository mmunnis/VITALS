using System.Diagnostics.CodeAnalysis;

namespace Vitals.Data.Lookups;

/// <summary>The lookup categories of spec 4.5. Stored with this exact spelling.</summary>
public static class LookupCategories
{
    public const string SystemType = "SystemType";
    public const string SystemClass = "SystemClass";
    public const string Environment = "Environment";
    public const string LinkType = "LinkType";

    public static IReadOnlyList<string> All { get; } = [SystemType, SystemClass, Environment, LinkType];

    /// <summary>Matches a category name ignoring case (URLs may use any case) and returns its stored spelling.</summary>
    public static bool TryNormalize(string? category, [NotNullWhen(true)] out string? canonical)
    {
        canonical = All.FirstOrDefault(c => string.Equals(c, category?.Trim(), StringComparison.OrdinalIgnoreCase));
        return canonical is not null;
    }
}
