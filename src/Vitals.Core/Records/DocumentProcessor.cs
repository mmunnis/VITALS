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
            .GroupBy(f => f.Key, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var extraKeys = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < incoming.ExtraFields.Count; i++)
        {
            var field = incoming.ExtraFields[i];
            var path = FieldPath.Root("extraFields").Index(i);
            var existedBefore = previousExtra.TryGetValue(field.Key, out var before) && before.Type == field.Type;
            errors.AddRange(FieldDefinitionRules.Validate(field, path, sectionKeys, registry, allowUnknownType: existedBefore));

            if (templateFieldKeys.Contains(field.Key))
            {
                errors.Add(new FieldError(path.Property("key"), "A template field already uses this key."));
            }
            else if (KeyRules.IsValid(field.Key) && !extraKeys.Add(field.Key))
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
                errors.Add(new FieldError(path, "This field is not part of the template or the record's added fields."));
                continue;
            }

            if (!registry.TryGet(field.Definition.Type, out var type))
            {
                if (value is not null)
                {
                    values[key] = value.DeepClone();
                }

                continue;
            }

            if (type.Normalize(value, field.Definition) is not { } normalized)
            {
                continue;
            }

            errors.AddRange(type.Validate(normalized, field.Definition, path, context));
            values[key] = normalized;
        }

        var missingRequired = layout.AllFields
            .Where(f => f.Definition.Required && !HasValue(f.Definition, values[f.Definition.Key]))
            .Select(f => f.Definition.Key)
            .ToList();

        var document = new RecordDocument
        {
            SchemaVersion = incoming.SchemaVersion,
            Values = values,
            ExtraSections = incoming.ExtraSections.ToList(),
            ExtraFields = incoming.ExtraFields.ToList(),
        }.Clone();

        return new DocumentResult(document, errors, missingRequired);
    }

    private bool HasValue(FieldDefinition definition, JsonNode? value) =>
        registry.TryGet(definition.Type, out var type) ? type.HasValue(value, definition) : value is not null;
}
