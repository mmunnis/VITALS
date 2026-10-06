using System.Text.Json.Nodes;
using Vitals.Core.Fields;

namespace Vitals.Core.Records;

/// <summary>Where a host name a record lists sits: a server's host, one of a server's DNS aliases, or any other field.</summary>
public enum HostSourceKind
{
    Server,
    ServerAlias,
    Field,
}

/// <summary>
/// A host name's place in a record: the field it is in (key and label), what it is there, and for a server's DNS alias
/// the host of that server.
/// </summary>
public sealed record HostSource(string FieldKey, string FieldLabel, HostSourceKind Kind, string? ServerHost);

/// <summary>
/// Says where a host name found in a record's <c>FieldIndex</c> (Host) terms comes from, so the record picker can
/// describe it: "Server in Harbor HR", "DNS alias of sqlclus01-n1, a server in SQLCLUS01", "Generic host name of
/// SQLCLUS01". Host names compare ignoring case, as the index stores them in lower case.
/// </summary>
public static class HostSources
{
    public static HostSource Find(EffectiveLayout layout, RecordDocument document, string fieldKey, string host)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(document);
        if (layout.Find(fieldKey)?.Definition is not { } definition)
        {
            return new HostSource(fieldKey, fieldKey, HostSourceKind.Field, null);
        }

        foreach (var server in Servers(definition, document.Values[fieldKey]))
        {
            var serverHost = Text(server["host"]);
            if (Same(serverHost, host))
            {
                return new HostSource(fieldKey, definition.Label, HostSourceKind.Server, null);
            }

            if (server["aliases"] is JsonArray aliases && aliases.Any(alias => Same(Text(alias), host)))
            {
                return new HostSource(fieldKey, definition.Label, HostSourceKind.ServerAlias, serverHost);
            }
        }

        return new HostSource(fieldKey, definition.Label, HostSourceKind.Field, null);
    }

    /// <summary>The servers of a server field, or of a list of servers; none for any other field.</summary>
    private static IEnumerable<JsonObject> Servers(FieldDefinition definition, JsonNode? value) => definition.Type switch
    {
        "server" when value is JsonObject server => [server],
        "list" when definition.Settings?["itemType"] is JsonValue itemType && itemType.TryGetValue<string>(out var type) && type == "server" && value is JsonArray items
            => items.OfType<JsonObject>(),
        _ => [],
    };

    private static string? Text(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text.Trim() : null;

    private static bool Same(string? a, string b) => a is not null && string.Equals(a, b.Trim(), StringComparison.OrdinalIgnoreCase);
}
