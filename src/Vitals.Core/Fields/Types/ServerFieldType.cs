using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;

/// <summary>Value: { id, host, ips[], role, environment, url, notes }.</summary>
public sealed class ServerFieldType : FieldTypeBase<NoSettings>
{
    private static readonly string[] Strings = ["host", "role", "environment", "url", "notes"];
    private static readonly string[] ShortStrings = ["host", "role", "environment", "url"];
    private static readonly string[] LongStrings = ["notes"];
    private static readonly char[] IpSeparators = [',', ' ', ';', '\n', '\r', '\t'];

    public override string Key => "server";

    public override string DisplayName => "Server";

    public override string Description => "A host with its IP addresses, role, environment, URL and notes.";

    public override bool IsScalar => false;

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition) =>
        ObjectValue.Normalize(value, Strings, static (source, result) =>
        {
            var ips = source["ips"];
            if (ips is null)
            {
                return false;
            }

            JsonArray list;
            if (JsonRead.IsString(ips))
            {
                list = new JsonArray(JsonRead.String(ips)!
                    .Split(IpSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(ip => (JsonNode?)JsonValue.Create(ip))
                    .ToArray());
            }
            else if (ips is JsonArray array)
            {
                list = new JsonArray(array
                    .Select(item => JsonRead.IsString(item) ? JsonRead.TrimmedString(item) is { } s ? JsonValue.Create(s) : null : item?.DeepClone())
                    .Where(item => item is not null)
                    .ToArray());
            }
            else
            {
                result["ips"] = ips.DeepClone();
                return true;
            }

            if (list.Count == 0)
            {
                return false;
            }

            result["ips"] = list;
            return true;
        });

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        if (value is not JsonObject server)
        {
            yield return Error(path, "Expected a server.");
            yield break;
        }

        foreach (var error in ObjectValue.WrongTypeErrors(server, Strings, path))
        {
            yield return error;
        }

        foreach (var error in ObjectValue.LengthErrors(server, ShortStrings, LongStrings, path))
        {
            yield return error;
        }

        var host = JsonRead.String(server["host"]);
        if (server["host"] is null)
        {
            yield return Error(path.Property("host"), "Enter a host name.");
        }
        else if (host is not null && !Validators.IsHostName(host))
        {
            yield return Error(path.Property("host"), $"{host} is not a valid host name.");
        }

        switch (server["ips"])
        {
            case null:
                break;
            case JsonArray ips:
                for (var i = 0; i < ips.Count; i++)
                {
                    var ip = JsonRead.String(ips[i]);
                    if (ip is null)
                    {
                        yield return Error(path.Property("ips").Index(i), "Expected text.");
                    }
                    else if (!Validators.IsIpAddress(ip))
                    {
                        yield return Error(path.Property("ips").Index(i), Validators.IpAddressError(ip));
                    }
                }

                break;
            default:
                yield return Error(path.Property("ips"), "Expected a list of IP addresses.");
                break;
        }

        if (JsonRead.String(server["environment"]) is { } environment && !context.IsKnownEnvironment(environment))
        {
            yield return Error(path.Property("environment"), $"{environment} is not a configured environment.");
        }

        if (JsonRead.String(server["url"]) is { } url && !Validators.IsHttpUrl(url))
        {
            yield return Error(path.Property("url"), Validators.HttpUrlMessage);
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => !string.IsNullOrWhiteSpace(ObjectValue.Str(value, "host"));

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition)
    {
        foreach (var text in ObjectValue.Short(value, "host", "role"))
        {
            yield return text;
        }

        foreach (var ip in Ips(value))
        {
            yield return new SearchText(ip, SearchWeight.Short);
        }

        if (ObjectValue.Str(value, "notes") is { Length: > 0 } notes)
        {
            yield return new SearchText(notes, SearchWeight.Long);
        }
    }

    public override IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition definition)
    {
        if (ObjectValue.Str(value, "host") is { Length: > 0 } host)
        {
            yield return IndexTerm.Of(IndexTermKind.Host, host);
        }

        foreach (var ip in Ips(value).Select(Validators.CanonicalIp).Distinct())
        {
            yield return IndexTerm.Of(IndexTermKind.Ip, ip);
        }

        if (ObjectValue.Str(value, "environment") is { Length: > 0 } environment)
        {
            yield return IndexTerm.Of(IndexTermKind.Environment, environment);
        }
    }

    private static IEnumerable<string> Ips(JsonNode? value) =>
        value is JsonObject { } server && server["ips"] is JsonArray ips
            ? ips.Select(JsonRead.String).OfType<string>()
            : [];
}
