using System.Globalization;
using System.Text.RegularExpressions;
using Vitals.Core.Fields;

namespace Vitals.Core.Search;

/// <summary>
/// Exact terms, written the same way when a document is indexed and when a query is read (spec 4a: "Host names, IP
/// addresses, KB numbers and certificate thumbprints are recognised and matched exactly, first"), each with a prefix
/// naming its kind: <c>host:</c> (host names and DNS aliases, lower case), <c>ip:</c> (the canonical address),
/// <c>kb:</c> (the number, "KB-0031" and "kb31" alike), <c>thumb:</c> (40 or 64 hex digits, lower case, separators
/// dropped) and <c>ext:</c> (an external reference's id, lower case).
/// </summary>
public static partial class ExactTerms
{
    public const string HostReason = "Host name";

    /// <summary>What a host name's terms start with.</summary>
    public const string HostPrefix = "host:";
    public const string IpReason = "IP address";
    public const string KnowledgeReason = "KB number";
    public const string ThumbprintReason = "Thumbprint";
    public const string ExternalReason = "External ID";

    public static ExactTerm Host(string host) => new($"{HostPrefix}{host.Trim().TrimEnd('.').ToLowerInvariant()}", HostReason);

    /// <summary>
    /// A host name's exact terms as an index holds them: the whole name and, when there is more than one label and the
    /// first has a digit, the first label too, which names the whole host (sub-project 4 spec section 9: <c>hrsql-p01</c>
    /// finds <c>hrsql-p01.corp.riverton.example</c> exactly). A first label with no digit is a word (<c>harbor</c> of
    /// <c>harbor.riverton.example</c>, <c>sqlprod</c>), so a search for that word isn't put behind every host it starts.
    /// </summary>
    public static IEnumerable<ExactTerm> Hosts(string host)
    {
        var whole = Host(host);
        yield return whole;
        var name = whole.Term[HostPrefix.Length..];
        var dot = name.IndexOf('.', StringComparison.Ordinal);
        if (dot > 0 && name.AsSpan(0, dot).ContainsAnyInRange('0', '9'))
        {
            yield return new ExactTerm(HostPrefix + name[..dot], HostReason, name);
        }
    }

    public static ExactTerm Ip(string ip) => new($"ip:{Validators.CanonicalIp(ip)}", IpReason);

    public static ExactTerm Knowledge(long number) => new(string.Create(CultureInfo.InvariantCulture, $"kb:{number}"), KnowledgeReason);

    public static ExactTerm External(string id) => new($"ext:{id.Trim().ToLowerInvariant()}", ExternalReason);

    /// <summary>A thumbprint's term when <paramref name="text"/> is one (40 or 64 hex digits, with or without colons, spaces or dashes).</summary>
    public static ExactTerm? Thumbprint(string text)
    {
        var hex = text.Trim().Replace(":", string.Empty, StringComparison.Ordinal).Replace(" ", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal);
        return hex.Length is 40 or 64 && hex.All(char.IsAsciiHexDigit) ? new ExactTerm($"thumb:{hex.ToLowerInvariant()}", ThumbprintReason) : null;
    }

    /// <summary>The exact terms one word of a query may be: a host name, an IP address, a KB number, a thumbprint, an external id.</summary>
    public static IReadOnlyList<ExactTerm> Of(string word)
    {
        var terms = new List<ExactTerm>();
        var trimmed = word.Trim();
        if (trimmed.Length == 0)
        {
            return terms;
        }

        if (Validators.IsIpAddress(trimmed))
        {
            terms.Add(Ip(trimmed));
        }
        else if (Validators.IsHostName(trimmed.TrimEnd('.')))
        {
            terms.Add(Host(trimmed));
        }

        if (KnowledgeNumber().Match(trimmed) is { Success: true } match
            && long.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            terms.Add(Knowledge(number));
        }

        if (Thumbprint(trimmed) is { } thumbprint)
        {
            terms.Add(thumbprint);
        }

        terms.Add(External(trimmed));
        return terms;
    }

    [GeneratedRegex(@"^kb-?0*([0-9]{1,9})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex KnowledgeNumber();
}
