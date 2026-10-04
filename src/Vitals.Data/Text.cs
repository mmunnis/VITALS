namespace Vitals.Data;

internal static class Text
{
    /// <summary>Cuts a string to at most <paramref name="length"/> characters without splitting a surrogate pair.</summary>
    public static string Truncate(string value, int length)
    {
        if (value.Length <= length)
        {
            return value;
        }

        if (length > 0 && char.IsHighSurrogate(value[length - 1]) && char.IsLowSurrogate(value[length]))
        {
            length--;
        }

        return value[..length];
    }
}
