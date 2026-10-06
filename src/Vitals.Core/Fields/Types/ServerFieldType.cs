using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;

/// <summary>
/// The server type's settings: which of a server's parts a template shows (sub-project 2 spec 3a), in order. Null
/// means <see cref="ServerFieldType.DefaultColumns"/>. Parts a template leaves out are still kept and checked.
/// </summary>
public sealed class ServerSettings
{
    public IReadOnlyList<string>? Columns { get; init; }
}

/// <summary>
/// Value: { id, host, aliases[], platform, ips[], role, environment, url, notes }. <c>aliases</c> are DNS aliases that
/// point at this server, checked and indexed as host names like <c>host</c>; <c>platform</c> is <c>physical</c> or
/// <c>virtual</c>.
/// </summary>
public sealed class ServerFieldType : FieldTypeBase<ServerSettings>
{
    /// <summary>The most DNS aliases one server can have.</summary>
    public const int MaxAliases = 50;

    /// <summary>The parts a template can show, in the order they are named in messages.</summary>
    public static readonly IReadOnlyList<string> Columns = ["host", "aliases", "platform", "ips", "role", "environment", "url", "notes"];

    /// <summary>The parts a template shows when it doesn't choose (every server field before 2c).</summary>
    public static readonly IReadOnlyList<string> DefaultColumns = ["host", "ips", "role", "environment", "url", "notes"];

    public static readonly IReadOnlyList<string> Platforms = ["physical", "virtual"];

    private static readonly string[] TextParts = ["host", "platform", "role", "environment", "url", "notes"];
    private static readonly string[] ShortStrings = ["host", "platform", "role", "environment", "url"];
    private static readonly string[] LongStrings = ["notes"];
    private static readonly char[] Separators = [',', ' ', ';', '\n', '\r', '\t'];

    public override string Key => "server";

    public override string DisplayName => "Server";

    public override string Description => "A host with its DNS aliases, platform, IP addresses, role, environment, URL and notes.";

    public override bool IsScalar => false;

    /// <summary>The columns a field shows: its template's choice, or <see cref="DefaultColumns"/>.</summary>
    public static IReadOnlyList<string> ColumnsOf(FieldDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var settings = JsonRead.Strings(definition.Settings?["columns"]);
        return settings is { Count: > 0 } chosen && chosen.All(Columns.Contains) ? chosen : DefaultColumns;
    }

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition) =>
        ObjectValue.Normalize(value, TextParts, static (source, result) =>
        {
            if (result["platform"] is { } platform && JsonRead.String(platform) is { } text)
            {
                result["platform"] = text.ToLowerInvariant();
            }

            var ips = CopyList(source["ips"], result, "ips", distinct: false);
            var aliases = CopyList(source["aliases"], result, "aliases", distinct: true);
            return ips || aliases;
        });

    protected override IEnumerable<FieldError> ValidateParsedSettings(ServerSettings settings, FieldPath path)
    {
        if (settings.Columns is not { } columns)
        {
            yield break;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < columns.Count; i++)
        {
            var column = columns[i];
            if (column is null || !Columns.Contains(column))
            {
                yield return Error(path.Property("columns").Index(i), $"Unknown column '{column}'. Choose from {string.Join(", ", Columns.Take(Columns.Count - 1))} and {Columns[^1]}.");
            }
            else if (!seen.Add(column))
            {
                yield return Error(path.Property("columns").Index(i), "This column is listed twice.");
            }
        }

        if (!columns.Contains("host"))
        {
            yield return Error(path.Property("columns"), "Servers always show their host.");
        }
    }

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

        foreach (var error in ObjectValue.WrongTypeErrors(server, TextParts, path))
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

        switch (server["aliases"])
        {
            case null:
                break;
            case JsonArray aliases:
                if (aliases.Count > MaxAliases)
                {
                    yield return Error(path.Property("aliases"), $"Use at most {MaxAliases} DNS aliases.");
                    break;
                }

                for (var i = 0; i < aliases.Count; i++)
                {
                    var alias = JsonRead.String(aliases[i]);
                    if (alias is null)
                    {
                        yield return Error(path.Property("aliases").Index(i), "Expected text.");
                    }
                    else if (!Validators.IsHostName(alias))
                    {
                        yield return Error(path.Property("aliases").Index(i), $"{alias} is not a valid host name.");
                    }
                }

                break;
            default:
                yield return Error(path.Property("aliases"), "Expected a list of host names.");
                break;
        }

        if (JsonRead.String(server["platform"]) is { } platform && !Platforms.Contains(platform))
        {
            yield return Error(path.Property("platform"), "Choose physical or virtual.");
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

        foreach (var alias in ListPart(value, "aliases"))
        {
            yield return new SearchText(alias, SearchWeight.Short);
        }

        foreach (var ip in ListPart(value, "ips"))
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

        foreach (var alias in ListPart(value, "aliases"))
        {
            yield return IndexTerm.Of(IndexTermKind.Host, alias);
        }

        foreach (var ip in ListPart(value, "ips").Select(Validators.CanonicalIp).Distinct())
        {
            yield return IndexTerm.Of(IndexTermKind.Ip, ip);
        }

        if (ObjectValue.Str(value, "environment") is { Length: > 0 } environment)
        {
            yield return IndexTerm.Of(IndexTermKind.Environment, environment);
        }
    }

    /// <summary>The strings of a list part (ips, aliases); other items are left to validation.</summary>
    private static IEnumerable<string> ListPart(JsonNode? value, string part) =>
        value is JsonObject { } server && server[part] is JsonArray items
            ? items.Select(JsonRead.String).OfType<string>()
            : [];

    /// <summary>
    /// Copies a list part: one text is split at commas, semicolons and white space; items are trimmed and blanks dropped
    /// (with <paramref name="distinct"/>, repeats too, ignoring case). Anything else is copied for validation to report.
    /// True when something was copied.
    /// </summary>
    private static bool CopyList(JsonNode? source, JsonObject result, string part, bool distinct)
    {
        IEnumerable<JsonNode?> items;
        if (source is null)
        {
            return false;
        }

        if (JsonRead.IsString(source))
        {
            items = JsonRead.String(source)!
                .Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(text => (JsonNode?)JsonValue.Create(text));
        }
        else if (source is JsonArray array)
        {
            items = array
                .Select(item => JsonRead.IsString(item) ? JsonRead.TrimmedString(item) is { } s ? JsonValue.Create(s) : null : item?.DeepClone())
                .Where(item => item is not null);
        }
        else
        {
            result[part] = source.DeepClone();
            return true;
        }

        if (distinct)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            items = items.Where(item => JsonRead.String(item) is not { } text || seen.Add(text));
        }

        var list = new JsonArray(items.ToArray());
        if (list.Count == 0)
        {
            return false;
        }

        result[part] = list;
        return true;
    }
}
