using System.Text.Json.Nodes;
using Vitals.Core.Export;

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

    /// <summary>One server: its host, then its other parts on a line.</summary>
    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context)
    {
        if (ObjectValue.Str(value, "host") is not { Length: > 0 } host)
        {
            return [];
        }

        var details = new[] { "environment", "role", "platform" }
            .Select(part => ObjectValue.Str(value, part))
            .Concat(ListPart(value, "ips"))
            .Where(text => !string.IsNullOrWhiteSpace(text))
            .ToList();
        List<ExportInline> inlines = [new TextRun(host, TextStyle.Mono)];
        if (details.Count > 0)
        {
            inlines.Add(new TextRun($" · {string.Join(" · ", details)}", TextStyle.Muted));
        }

        return ExportValues.Row(definition.Label, inlines);
    }

    private static readonly Dictionary<string, ExportColumn> ExportColumns = new(StringComparer.Ordinal)
    {
        ["host"] = new("Host"),
        ["aliases"] = new("DNS aliases"),
        ["platform"] = new("Platform"),
        ["ips"] = new("IP", ColumnWidth.Ip),
        ["role"] = new("Role"),
        ["url"] = new("URL"),
        ["notes"] = new("Notes"),
    };

    /// <summary>
    /// A list of servers as the sample's table: the template's columns (<see cref="ColumnsOf"/>) that any server fills,
    /// with a row per environment heading its servers ("Production · 3 servers"), environments in the order they first
    /// appear. An empty URL reads "None".
    /// </summary>
    public static TableBlock Table(IReadOnlyList<JsonNode?> servers, FieldDefinition itemDefinition)
    {
        var present = servers.Where(s => ObjectValue.Str(s, "host") is { Length: > 0 }).ToList();
        var columns = ColumnsOf(itemDefinition)
            .Where(c => c != "environment" && (c is "host" or "url" || present.Any(s => Cell(s, c).Count > 0)))
            .ToList();
        var rows = new List<ExportRow>();
        foreach (var group in present.GroupBy(s => ObjectValue.Str(s, "environment") ?? string.Empty))
        {
            var count = group.Count();
            rows.Add(new ExportGroupRow(group.Key.Length > 0 ? group.Key : "No environment", ExportText.Count(count, "server", "servers")));
            rows.AddRange(group.Select(server => new ExportDataRow(columns.Select(c => Shown(server, c)).ToList())));
        }

        if (!present.Any(s => Cell(s, "url").Count > 0))
        {
            var url = columns.IndexOf("url");
            columns.Remove("url");
            rows = rows.Select(r => r is ExportDataRow data && url >= 0 ? new ExportDataRow(data.Cells.Where((_, i) => i != url).ToList()) : r).ToList();
        }

        return new TableBlock(columns.Select(c => ExportColumns[c]).ToList(), rows);
    }

    private static IReadOnlyList<ExportInline> Shown(JsonNode? server, string column) =>
        Cell(server, column) is { Count: 0 } && column == "url" ? [new TextRun("None", TextStyle.Muted)] : Cell(server, column);

    private static IReadOnlyList<ExportInline> Cell(JsonNode? server, string column) => column switch
    {
        "host" => ExportValues.Text(ObjectValue.Str(server, "host"), TextStyle.Mono),
        "aliases" or "ips" => ExportValues.Lines(ListPart(server, column).Select(text => ExportValues.Text(text, TextStyle.Mono))),
        "platform" => ObjectValue.Str(server, "platform") is { Length: > 0 } platform ? [new TextRun(char.ToUpperInvariant(platform[0]) + platform[1..])] : [],
        "url" => ObjectValue.Str(server, "url") is { Length: > 0 } url
            ? [ExportValues.Link(url, Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.AbsolutePath == "/" && uri.Query.Length == 0 ? uri.Host : url)]
            : [],
        _ => ExportValues.Text(ObjectValue.Str(server, column)),
    };
}
