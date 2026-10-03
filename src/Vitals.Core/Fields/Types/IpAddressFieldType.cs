using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;

public sealed class IpAddressFieldType : FieldTypeBase<NoSettings>
{
    public override string Key => "ipAddress";

    public override string DisplayName => "IP address";

    public override string Description => "An IPv4 or IPv6 address.";

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition) => NormalizeString(value);

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        var s = JsonRead.String(value);
        if (s is null)
        {
            yield return Error(path, "Expected text.");
        }
        else if (!Validators.IsIpAddress(s))
        {
            yield return Error(path, Validators.IpAddressError(s));
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => !string.IsNullOrWhiteSpace(JsonRead.String(value));

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition)
    {
        if (JsonRead.String(value) is { Length: > 0 } s)
        {
            yield return new SearchText(s, SearchWeight.Short);
        }
    }

    public override IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition definition)
    {
        if (JsonRead.String(value) is { Length: > 0 } s)
        {
            yield return IndexTerm.Of(IndexTermKind.Ip, Canonical(s));
        }
    }

    private static string Canonical(string s)
    {
        if (!Validators.IsIpAddress(s))
        {
            return s;
        }

        // IPAddress reads leading-zero IPv4 octets as octal, so IPv4 is normalised as decimal by hand.
        return s.Contains(':', StringComparison.Ordinal)
            ? IPAddress.Parse(s).ToString()
            : string.Join('.', s.Split('.').Select(part => int.Parse(part, CultureInfo.InvariantCulture)));
    }
}
