namespace Vitals.Core.Fields;

public sealed record SectionDefinition
{
    public required string Key { get; init; }
    public required string Title { get; init; }
    public int Order { get; init; }
}
