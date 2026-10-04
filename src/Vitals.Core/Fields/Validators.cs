using System.Globalization;
using System.Net;
using System.Net.Mail;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace Vitals.Core.Fields;

public static partial class Validators
{
    public const string HttpUrlMessage = "Enter a full address starting with http:// or https://.";
    public const string DateMessage = "Enter a date as YYYY-MM-DD.";

    [GeneratedRegex(@"^[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?\z")]
    private static partial Regex HostLabel();

    public static bool IsIPv4(string value)
    {
        var parts = value.Split('.');
        if (parts.Length != 4)
        {
            return false;
        }

        foreach (var part in parts)
        {
            if (part.Length is 0 or > 3 || !part.All(char.IsAsciiDigit))
            {
                return false;
            }

            if (int.Parse(part, CultureInfo.InvariantCulture) > 255)
            {
                return false;
            }
        }

        return true;
    }

    public static bool IsIPv6(string value) =>
        value.Contains(':', StringComparison.Ordinal)
        && value.IndexOfAny(['[', ']', '/', '%']) < 0
        && IPAddress.TryParse(value, out var address)
        && address.AddressFamily == AddressFamily.InterNetworkV6;

    public static bool IsIpAddress(string value) => IsIPv4(value) || IsIPv6(value);

    /// <summary>
    /// The form used for index terms. IPv4 is normalised as decimal octets (IPAddress would read leading zeros as octal);
    /// IPv6 uses the framework's canonical text; anything invalid is just trimmed and lower-cased.
    /// </summary>
    public static string CanonicalIp(string s)
    {
        var trimmed = s.Trim();
        if (!IsIpAddress(trimmed))
        {
            return trimmed.ToLowerInvariant();
        }

        return trimmed.Contains(':', StringComparison.Ordinal)
            ? IPAddress.Parse(trimmed).ToString()
            : string.Join('.', trimmed.Split('.').Select(part => int.Parse(part, CultureInfo.InvariantCulture)));
    }

    public static string IpAddressError(string value) =>
        value.All(c => char.IsAsciiDigit(c) || c == '.')
            ? $"{value} is not a valid IPv4 address."
            : $"{value} is not a valid IP address.";

    /// <summary>RFC 1123 host name; internationalized names are checked in their ASCII (punycode) form.</summary>
    public static bool IsHostName(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 253)
        {
            return false;
        }

        string ascii;
        try
        {
            ascii = new IdnMapping().GetAscii(value);
        }
        catch (ArgumentException)
        {
            return false;
        }

        var labels = ascii.Split('.');
        return ascii.Length <= 253
            && labels.All(label => HostLabel().IsMatch(label))
            && !labels[^1].All(char.IsAsciiDigit);
    }

    public static bool IsHttpUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && !string.IsNullOrEmpty(uri.Host)
        && string.IsNullOrEmpty(uri.UserInfo);

    public static bool IsEmail(string value) =>
        MailAddress.TryCreate(value, out var address)
        && string.Equals(address.Address, value, StringComparison.OrdinalIgnoreCase);

    public static bool TryParseDate(string? value, out DateOnly date) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
}
