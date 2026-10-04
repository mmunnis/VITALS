using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Templates;

namespace Vitals.Core.Records;

public sealed record DocumentResult(RecordDocument Document, IReadOnlyList<FieldError> Errors, IReadOnlyList<string> MissingRequired)
{
    public bool IsValid => Errors.Count == 0;
}

/// <summary>
/// The save pipeline for a record document: checks record-only sections and fields, normalizes every value
/// (trim, sanitize, assign ids), validates it, and reports empty required fields without blocking the save.
/// </summary>
public sealed class DocumentProcessor(FieldTypeRegistry registry)
{
    public DocumentResult Process(
        RecordDocument incoming,
        TemplateDefinition template,
        IFieldValidationContext context,
        RecordDocument? previous = null)
    {
        var errors = new List<FieldError>();
        var withCore = CoreFields.WithCore(template);
        var templateSectionKeys = withCore.Sections.Select(s => s.Key).ToHashSet(StringComparer.Ordinal);
        var templateFieldKeys = withCore.Fields.Select(f => f.Key).ToHashSet(StringComparer.Ordinal);

        var sectionKeys = new HashSet<string>(templateSectionKeys, StringComparer.Ordinal);
        for (var i = 0; i < incoming.ExtraSections.Count; i++)
        {
            var section = incoming.ExtraSections[i];
            var path = FieldPath.Root("extraSections").Index(i);
            if (section is null)
            {
                errors.Add(new FieldError(path, "Expected a section."));
                continue;
            }

            if (!KeyRules.IsValid(section.Key))
            {
                errors.Add(new FieldError(path.Property("key"), KeyRules.InvalidMessage));
            }
            else if (templateSectionKeys.Contains(section.Key))
            {
                errors.Add(new FieldError(path.Property("key"), "The template already has a section with this key."));
            }
            else if (!sectionKeys.Add(section.Key))
            {
                errors.Add(new FieldError(path.Property("key"), "Two sections share this key."));
            }

            if (string.IsNullOrWhiteSpace(section.Title))
            {
                errors.Add(new FieldError(path.Property("title"), "Enter a section title."));
            }
        }

        var previousExtra = (previous?.ExtraFields ?? [])
            .Where(f => f?.Key is not null)
            .GroupBy(f => f.Key, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var extraKeys = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < incoming.ExtraFields.Count; i++)
        {
            var field = incoming.ExtraFields[i];
            var path = FieldPath.Root("extraFields").Index(i);
            if (field is null)
            {
                errors.Add(new FieldError(path, "Expected a field."));
                continue;
            }

            FieldDefinition? before = null;
            var existedBefore = field.Key is not null && previousExtra.TryGetValue(field.Key, out before) && before.Type == field.Type;

            // A field the stored record already had, of a type this build cannot fully understand (for example a list whose
            // item type is unknown after a downgrade), keeps its stored settings unchecked, but only while the client sends
            // those settings back unchanged. Any edit to them is validated normally. The value is read-only below.
            var keptAsStored = existedBefore && IsReadOnly(field) && JsonNode.DeepEquals(before!.Settings, field.Settings);
            errors.AddRange(FieldDefinitionRules.Validate(field, path, sectionKeys, registry, allowUnknownType: existedBefore, validateSettings: !keptAsStored));

            if (before is not null && !string.IsNullOrWhiteSpace(field.Type) && !FieldShape.SameShape(before, field))
            {
                errors.Add(new FieldError(path.Property("type"), TemplateDefinitionValidator.TypeChangeMessage));
            }

            if (field.Key is not null && templateFieldKeys.Contains(field.Key))
            {
                errors.Add(new FieldError(path.Property("key"), "A template field already uses this key."));
            }
            else if (field.Key is not null && KeyRules.IsValid(field.Key) && !extraKeys.Add(field.Key))
            {
                errors.Add(new FieldError(path.Property("key"), "Two fields share this key."));
            }
        }

        var layout = EffectiveLayout.Build(template, incoming);
        var values = new JsonObject();
        foreach (var (key, value) in incoming.Values)
        {
            var path = FieldPath.ForValue(key);
            var field = layout.Find(key);
            if (field is null)
            {
                if (value is not null)
                {
                    errors.Add(new FieldError(path, "This field is not part of the template or the record's added fields."));
                }

                continue;
            }

            if (!registry.TryGet(field.Definition.Type, out var type) || !type.Understands(field.Definition))
            {
                // A field this build cannot fully understand is read-only here; its stored value is carried forward below.
                continue;
            }

            if (type.Normalize(value, field.Definition) is not { } normalized)
            {
                continue;
            }

            errors.AddRange(type.Validate(normalized, field.Definition, path, context));
            values[key] = normalized;
        }

        // Values this build cannot fully understand are kept whether or not the incoming document mentions them.
        foreach (var field in layout.AllFields)
        {
            if (IsReadOnly(field.Definition) && previous?.Values[field.Definition.Key] is { } kept)
            {
                values[field.Definition.Key] = kept.DeepClone();
            }
        }

        var missingRequired = layout.AllFields
            .Where(f => f.Definition.Required && !HasValue(f.Definition, values[f.Definition.Key]))
            .Select(f => f.Definition.Key)
            .ToList();

        var document = new RecordDocument
        {
            SchemaVersion = RecordDocument.CurrentSchemaVersion,
            Values = values,
            ExtraSections = incoming.ExtraSections.ToList(),
            ExtraFields = incoming.ExtraFields.ToList(),
        }.Clone();

        return new DocumentResult(document, errors, missingRequired);
    }

    private bool IsReadOnly(FieldDefinition definition) =>
        !registry.TryGet(definition.Type, out var type) || !type.Understands(definition);

    private bool HasValue(FieldDefinition definition, JsonNode? value) =>
        registry.TryGet(definition.Type, out var type) ? type.HasValue(value, definition) : value is not null;
}
