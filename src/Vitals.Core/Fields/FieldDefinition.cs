using System.Text.Json.Nodes;

namespace Vitals.Core.Fields;

/// <summary>One field in a template or added to a single record.</summary>
public sealed record FieldDefinition
{
    public required string Key { get; init; }
    public required string Section { get; init; }
    public required string Label { get; init; }
    public required string Type { get; init; }
    public JsonObject? Settings { get; init; }
    public string? Help { get; init; }
    public bool Required { get; init; }
    public int Order { get; init; }
    public bool Pinned { get; init; }
}
