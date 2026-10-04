using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Data.Records;

namespace Vitals.Api.Contracts;

/// <summary>Where a component sits: under a top-level component of its system, or (null) directly under the system.</summary>
public sealed record PlacementRequest
{
    public required Guid? ParentComponentId { get; init; }

    /// <summary>Order among its siblings: 0 or more.</summary>
    public required int SortOrder { get; init; }

    public ComponentPlacement ToPlacement() => new(ParentComponentId, SortOrder);
}

/// <summary>
/// A new component of the system in the URL. Without <see cref="Placement"/> it goes directly under the system, with sort order 0.
/// Placement errors are keyed <c>placement.parentComponentId</c>.
/// </summary>
public sealed record CreateComponentRequest
{
    public required string Name { get; init; }

    public string? ShortDescription { get; init; }

    public IReadOnlyList<string?>? Aliases { get; init; }

    /// <summary>Lookup SystemType (optional for a component).</summary>
    public string? TypeCode { get; init; }

    public string? OwnerName { get; init; }

    public string? OwnerEmail { get; init; }

    /// <summary>A component template. The record follows its current version.</summary>
    public required Guid TemplateId { get; init; }

    public PlacementRequest? Placement { get; init; }

    public JsonObject? Values { get; init; }

    public IReadOnlyList<SectionDefinition>? ExtraSections { get; init; }

    public IReadOnlyList<FieldDefinition>? ExtraFields { get; init; }

    /// <summary>Errors the endpoint answers before the service runs (see <see cref="RecordDocuments.Problems"/>).</summary>
    public IReadOnlyList<FieldError> Problems() => RecordDocuments.Problems(Values, ExtraSections, ExtraFields, isSave: false);

    public RecordInput ToInput() => new()
    {
        Name = Name,
        ShortDescription = ShortDescription,
        Aliases = Aliases,
        TypeCode = TypeCode,
        OwnerName = OwnerName,
        OwnerEmail = OwnerEmail,
        TemplateId = TemplateId,
        Placement = Placement?.ToPlacement(),
        Document = RecordDocuments.Create(Values, ExtraSections, ExtraFields),
    };
}

/// <summary>
/// A whole-component save. Every member must be sent except <see cref="Placement"/>: leaving it out keeps the
/// component where it is, so a form without the tree never moves anything (spec 11).
/// </summary>
public sealed record UpdateComponentRequest
{
    public required string Name { get; init; }

    public required string? ShortDescription { get; init; }

    public required IReadOnlyList<string?>? Aliases { get; init; }

    public required string? TypeCode { get; init; }

    public required string? OwnerName { get; init; }

    public required string? OwnerEmail { get; init; }

    public PlacementRequest? Placement { get; init; }

    public required JsonObject Values { get; init; }

    public required IReadOnlyList<SectionDefinition> ExtraSections { get; init; }

    public required IReadOnlyList<FieldDefinition> ExtraFields { get; init; }

    public required Guid ConcurrencyStamp { get; init; }

    /// <summary>Errors the endpoint answers before the service runs (see <see cref="RecordDocuments.Problems"/>).</summary>
    public IReadOnlyList<FieldError> Problems() => RecordDocuments.Problems(Values, ExtraSections, ExtraFields, isSave: true);

    public RecordInput ToInput() => new()
    {
        Name = Name,
        ShortDescription = ShortDescription,
        Aliases = Aliases,
        TypeCode = TypeCode,
        OwnerName = OwnerName,
        OwnerEmail = OwnerEmail,
        Placement = Placement?.ToPlacement(),
        Document = RecordDocuments.Create(Values, ExtraSections, ExtraFields),
        ConcurrencyStamp = ConcurrencyStamp,
    };
}

/// <summary>Moves a component within its system without resending the record. Errors are keyed <c>parentComponentId</c>.</summary>
public sealed record MoveComponentRequest
{
    /// <summary>A top-level component of the same system, or null for directly under the system.</summary>
    public required Guid? ParentComponentId { get; init; }

    public required int SortOrder { get; init; }

    /// <summary>The stamp the editor read.</summary>
    public required Guid ConcurrencyStamp { get; init; }
}
