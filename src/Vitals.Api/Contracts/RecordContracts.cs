using System.Text.Json.Nodes;
using Vitals.Api.Http;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Data.Records;

namespace Vitals.Api.Contracts;

/// <summary>
/// The record read model (spec 5): the record's columns, the effective layout to render it with, its values and
/// record-only sections and fields, the pinned and missing required fields, its components, knowledge-entry counts and
/// watched dates. The client renders a record from this alone. Send <see cref="ConcurrencyStamp"/> back with the next save.
/// </summary>
public sealed record RecordResponse
{
    public required Guid Id { get; init; }

    public required RecordKind Kind { get; init; }

    /// <summary>Components only: the root system.</summary>
    public required Guid? SystemId { get; init; }

    public required string? SystemName { get; init; }

    /// <summary>Components only: the component this one sits under, or null when it sits directly under its system.</summary>
    public required Guid? ParentComponentId { get; init; }

    public required int SortOrder { get; init; }

    public required string Name { get; init; }

    public required string? ShortDescription { get; init; }

    public required IReadOnlyList<string> Aliases { get; init; }

    public required string? TypeCode { get; init; }

    /// <summary>Systems only.</summary>
    public required string? ClassCode { get; init; }

    public required string? OwnerName { get; init; }

    public required string? OwnerEmail { get; init; }

    public required Guid TemplateId { get; init; }

    public required string TemplateName { get; init; }

    /// <summary>The template version this record follows.</summary>
    public required int TemplateVersion { get; init; }

    /// <summary>The template's newest version. When it is higher than <see cref="TemplateVersion"/>, an editor may upgrade.</summary>
    public required int TemplateCurrentVersion { get; init; }

    /// <summary>Sections in display order, each with its fields in display order.</summary>
    public required IReadOnlyList<LayoutSectionResponse> Layout { get; init; }

    /// <summary>
    /// Values keyed by field key. Each secret value carries <c>hasStoredValue</c> (true when a value is stored for it);
    /// the server ignores it when a save sends it back.
    /// </summary>
    public required JsonObject Values { get; init; }

    /// <summary>Sections added to this record only.</summary>
    public required IReadOnlyList<SectionDefinitionResponse> ExtraSections { get; init; }

    /// <summary>Fields added to this record only.</summary>
    public required IReadOnlyList<FieldDefinitionResponse> ExtraFields { get; init; }

    /// <summary>Keys of the pinned fields, in layout order, for the record's header.</summary>
    public required IReadOnlyList<string> PinnedFields { get; init; }

    /// <summary>Keys of required fields that are empty. A completeness rule: it never blocks a save.</summary>
    public required IReadOnlyList<string> MissingRequired { get; init; }

    public required DateTime? LastReviewedAt { get; init; }

    public required string? LastReviewedBy { get; init; }

    public required DateOnly NextReviewDue { get; init; }

    public required bool IsArchived { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required string CreatedBy { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public required string UpdatedBy { get; init; }

    /// <summary>
    /// A system's component tree, or a component's sub-components: the active ones or, for an archived record, the
    /// ones archived together with it.
    /// </summary>
    public required IReadOnlyList<ComponentNodeResponse> Components { get; init; }

    /// <summary>Knowledge entries filed on this record itself.</summary>
    public required int KnowledgeEntryCount { get; init; }

    /// <summary>Knowledge entries of this record and of the components in <see cref="Components"/>.</summary>
    public required int KnowledgeEntryCountWithComponents { get; init; }

    /// <summary>Watched dates of this record and of the components in <see cref="Components"/>, soonest first.</summary>
    public required IReadOnlyList<ExpiringItemResponse> Expiring { get; init; }

    public required Guid ConcurrencyStamp { get; init; }

    public static RecordResponse From(RecordDetails record) => new()
    {
        Id = record.Id,
        Kind = record.Kind,
        SystemId = record.SystemId,
        SystemName = record.SystemName,
        ParentComponentId = record.ParentComponentId,
        SortOrder = record.SortOrder,
        Name = record.Name,
        ShortDescription = record.ShortDescription,
        Aliases = record.Aliases,
        TypeCode = record.TypeCode,
        ClassCode = record.ClassCode,
        OwnerName = record.OwnerName,
        OwnerEmail = record.OwnerEmail,
        TemplateId = record.TemplateId,
        TemplateName = record.TemplateName,
        TemplateVersion = record.TemplateVersion,
        TemplateCurrentVersion = record.TemplateCurrentVersion,
        Layout = record.Layout.Sections.Select(LayoutSectionResponse.From).ToList(),
        Values = record.ReadValues,
        ExtraSections = record.Document.ExtraSections.Select(SectionDefinitionResponse.From).ToList(),
        ExtraFields = record.Document.ExtraFields.Select(FieldDefinitionResponse.From).ToList(),
        PinnedFields = record.Layout.AllFields.Where(f => f.Definition.Pinned).Select(f => f.Definition.Key).ToList(),
        MissingRequired = record.MissingRequired,
        LastReviewedAt = record.LastReviewedAt,
        LastReviewedBy = record.LastReviewedBy,
        NextReviewDue = record.NextReviewDue,
        IsArchived = record.IsArchived,
        CreatedAt = record.CreatedAt,
        CreatedBy = record.CreatedBy,
        UpdatedAt = record.UpdatedAt,
        UpdatedBy = record.UpdatedBy,
        Components = record.Components.Select(ComponentNodeResponse.From).ToList(),
        KnowledgeEntryCount = record.KnowledgeEntryCount,
        KnowledgeEntryCountWithComponents = record.KnowledgeEntryCountWithComponents,
        Expiring = record.Expiring.Select(ExpiringItemResponse.From).ToList(),
        ConcurrencyStamp = record.ConcurrencyStamp,
    };
}

/// <param name="Source"><c>template</c>, or <c>record</c> for a section added to this record only.</param>
public sealed record LayoutSectionResponse(string Key, string Title, int Order, FieldSource Source, IReadOnlyList<LayoutFieldResponse> Fields)
{
    public static LayoutSectionResponse From(EffectiveSection section) => new(
        section.Section.Key,
        section.Section.Title,
        section.Section.Order,
        section.Source,
        section.Fields.Select(LayoutFieldResponse.From).ToList());
}

/// <summary>A field's effective definition.</summary>
/// <param name="Source"><c>template</c>, or <c>record</c> for a field added to this record only.</param>
public sealed record LayoutFieldResponse(
    string Key,
    string Section,
    string Label,
    string Type,
    JsonObject? Settings,
    string? Help,
    bool Required,
    int Order,
    bool Pinned,
    FieldSource Source)
{
    public static LayoutFieldResponse From(EffectiveField field) => new(
        field.Definition.Key,
        field.Definition.Section,
        field.Definition.Label,
        field.Definition.Type,
        field.Definition.Settings,
        field.Definition.Help,
        field.Definition.Required,
        field.Definition.Order,
        field.Definition.Pinned,
        field.Source);
}

/// <summary>A component in a system's tree, with its sub-components.</summary>
public sealed record ComponentNodeResponse(
    Guid Id,
    Guid? ParentComponentId,
    string Name,
    string? ShortDescription,
    string? TypeCode,
    Guid TemplateId,
    int SortOrder,
    DateOnly NextReviewDue,
    bool IsArchived,
    IReadOnlyList<ComponentNodeResponse> Children)
{
    public static ComponentNodeResponse From(ComponentNode node) => new(
        node.Id,
        node.ParentComponentId,
        node.Name,
        node.ShortDescription,
        node.TypeCode,
        node.TemplateId,
        node.SortOrder,
        node.NextReviewDue,
        node.IsArchived,
        node.Children.Select(From).ToList());
}

/// <summary>A watched date (certificate, secret or date field) of the record or of a component under it.</summary>
/// <param name="ItemId">The list item or object value the date belongs to; null for a plain date field.</param>
public sealed record ExpiringItemResponse(Guid RecordId, string RecordName, string FieldKey, Guid? ItemId, WatchKind Kind, string Name, DateOnly ExpiresOn)
{
    public static ExpiringItemResponse From(ExpiringItem item) =>
        new(item.RecordId, item.RecordName, item.FieldKey, item.ItemId, item.Kind, item.Name, item.ExpiresOn);
}

/// <summary>A system in the systems list.</summary>
/// <param name="Aliases">Every alias, so the list can say which one a name filter matched.</param>
/// <param name="ExpiringSoon">
/// Certificates and secrets of the system and its components that have expired or expire within 30 days (today is the
/// UTC day). An active system leaves out archived components; an archived one counts the components archived with it.
/// </param>
/// <param name="SoonestExpiry">The earliest expiry date among the counted items, or null when there are none.</param>
public sealed record SystemListItemResponse(
    Guid Id,
    string Name,
    string? ShortDescription,
    IReadOnlyList<string> Aliases,
    string? TypeCode,
    string? ClassCode,
    string? OwnerName,
    string? OwnerEmail,
    Guid TemplateId,
    string TemplateName,
    DateOnly NextReviewDue,
    DateTime? LastReviewedAt,
    bool IsArchived,
    DateTime UpdatedAt,
    int ExpiringSoon,
    DateOnly? SoonestExpiry)
{
    public static SystemListItemResponse From(SystemSummary system) => new(
        system.Id,
        system.Name,
        system.ShortDescription,
        system.Aliases,
        system.TypeCode,
        system.ClassCode,
        system.OwnerName,
        system.OwnerEmail,
        system.TemplateId,
        system.TemplateName,
        system.NextReviewDue,
        system.LastReviewedAt,
        system.IsArchived,
        system.UpdatedAt,
        system.ExpiringSoon,
        system.SoonestExpiry);

    public static PagedResult<SystemListItemResponse> Page(PagedResult<SystemSummary> page) =>
        new(page.Items.Select(From).ToList(), page.Total, page.Page, page.PageSize);
}

/// <summary>
/// A new system (spec 5 write model). <see cref="Values"/>, <see cref="ExtraSections"/> and <see cref="ExtraFields"/>
/// may be left out; the record then starts empty. Errors are keyed by these property names (<c>name</c>,
/// <c>typeCode</c>, <c>values.environments[&lt;id&gt;].ips[1]</c>, <c>extraFields[0].key</c>).
/// </summary>
public sealed record CreateSystemRequest
{
    public required string Name { get; init; }

    public string? ShortDescription { get; init; }

    public IReadOnlyList<string?>? Aliases { get; init; }

    /// <summary>Lookup SystemType (required for a system).</summary>
    public string? TypeCode { get; init; }

    /// <summary>Lookup SystemClass (required for a system).</summary>
    public string? ClassCode { get; init; }

    public string? OwnerName { get; init; }

    public string? OwnerEmail { get; init; }

    /// <summary>A system template. The record follows its current version.</summary>
    public required Guid TemplateId { get; init; }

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
        ClassCode = ClassCode,
        OwnerName = OwnerName,
        OwnerEmail = OwnerEmail,
        TemplateId = TemplateId,
        Document = RecordDocuments.Create(Values, ExtraSections, ExtraFields),
    };
}

/// <summary>
/// A whole-system save (spec 5 write model). It replaces everything the editor owns, so every member must be sent:
/// null clears an optional column; send <c>{}</c> and <c>[]</c> for no values, sections or fields.
/// <see cref="ConcurrencyStamp"/> is the stamp the editor read.
/// </summary>
public sealed record UpdateSystemRequest
{
    public required string Name { get; init; }

    public required string? ShortDescription { get; init; }

    public required IReadOnlyList<string?>? Aliases { get; init; }

    public required string? TypeCode { get; init; }

    public required string? ClassCode { get; init; }

    public required string? OwnerName { get; init; }

    public required string? OwnerEmail { get; init; }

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
        ClassCode = ClassCode,
        OwnerName = OwnerName,
        OwnerEmail = OwnerEmail,
        Document = RecordDocuments.Create(Values, ExtraSections, ExtraFields),
        ConcurrencyStamp = ConcurrencyStamp,
    };
}

/// <summary>The write model's document parts, which sit beside the columns in the requests.</summary>
internal static class RecordDocuments
{
    public static RecordDocument Create(JsonObject? values, IReadOnlyList<SectionDefinition>? sections, IReadOnlyList<FieldDefinition>? fields) => new()
    {
        Values = values ?? [],
        ExtraSections = [.. sections ?? []],
        ExtraFields = [.. fields ?? []],
    };

    /// <summary>
    /// What the endpoint refuses before the service runs, keyed by the request's property names:
    /// <list type="bullet">
    /// <item>on a save, a document part sent as null. A save replaces the whole document, so a null part would
    /// silently empty it. (The JSON layer already refuses a part that is left out.)</item>
    /// <item>a key repeated in an object inside <c>values</c> or a field's <c>settings</c> (<see cref="RequestJson"/>).</item>
    /// </list>
    /// </summary>
    public static IReadOnlyList<FieldError> Problems(JsonObject? values, IReadOnlyList<SectionDefinition>? sections, IReadOnlyList<FieldDefinition>? fields, bool isSave)
    {
        var errors = new List<FieldError>();
        if (isSave && values is null)
        {
            errors.Add(new FieldError("values", "Send the record's values ({} when there are none)."));
        }

        if (isSave && sections is null)
        {
            errors.Add(new FieldError("extraSections", "Send the record's own sections ([] when there are none)."));
        }

        if (isSave && fields is null)
        {
            errors.Add(new FieldError("extraFields", "Send the record's own fields ([] when there are none)."));
        }

        if (RequestJson.RepeatedKey(values, "values") is { } repeated)
        {
            errors.Add(repeated);
        }

        errors.AddRange(RequestJson.RepeatedKeysInSettings(fields, "extraFields"));
        return errors;
    }
}
