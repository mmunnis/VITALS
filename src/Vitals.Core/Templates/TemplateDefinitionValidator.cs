using Vitals.Core.Fields;

namespace Vitals.Core.Templates;

public sealed class TemplateDefinitionValidator(FieldTypeRegistry registry)
{
    public const string TypeChangeMessage = "Add a new field instead of changing the type of an existing one.";

    /// <param name="earlierVersions">Every earlier version of this template (a key may never change type, spec 4.4).</param>
    public IReadOnlyList<FieldError> Validate(TemplateDefinition definition, IEnumerable<TemplateDefinition>? earlierVersions = null)
    {
        var errors = new List<FieldError>();
        var sectionKeys = new HashSet<string>(StringComparer.Ordinal);
        var sections = definition.Sections ?? [];
        var fields = definition.Fields ?? [];
        for (var i = 0; i < sections.Count; i++)
        {
            var section = sections[i];
            var path = FieldPath.Root("sections").Index(i);
            if (section is null)
            {
                errors.Add(new FieldError(path, "Expected a section."));
                continue;
            }

            if (!KeyRules.IsValid(section.Key))
            {
                errors.Add(new FieldError(path.Property("key"), KeyRules.InvalidMessage));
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

        foreach (var core in CoreFields.CreateSections())
        {
            sectionKeys.Add(core.Key);
        }

        var coreFields = CoreFields.CreateFields().ToDictionary(f => f.Key, StringComparer.Ordinal);
        var earlierFields = (earlierVersions ?? [])
            .SelectMany(version => CoreFields.WithCore(version).Fields)
            .ToLookup(f => f.Key, StringComparer.Ordinal);
        var fieldKeys = new HashSet<string>(StringComparer.Ordinal);

        for (var i = 0; i < fields.Count; i++)
        {
            var declared = fields[i];
            var path = FieldPath.Root("fields").Index(i);
            if (declared is null)
            {
                errors.Add(new FieldError(path, "Expected a field."));
                continue;
            }

            // A template may re-declare a core field (to relabel it) without restating its settings.
            FieldDefinition? coreField = null;
            if (declared.Key is { } declaredKey && coreFields.TryGetValue(declaredKey, out var found))
            {
                coreField = found;
            }

            var field = coreField is not null && declared.Settings is null && string.Equals(declared.Type, coreField.Type, StringComparison.Ordinal)
                ? declared with { Settings = coreField.Settings }
                : declared;
            errors.AddRange(FieldDefinitionRules.Validate(field, path, sectionKeys, registry));

            if (KeyRules.IsValid(field.Key) && !fieldKeys.Add(field.Key))
            {
                errors.Add(new FieldError(path.Property("key"), "Two fields share this key."));
            }

            if (coreField is not null)
            {
                if (!string.Equals(field.Section, coreField.Section, StringComparison.Ordinal))
                {
                    errors.Add(new FieldError(path.Property("section"), "Core fields stay in their section."));
                }

                if (!FieldShape.SameShape(coreField, field))
                {
                    errors.Add(new FieldError(path.Property("type"), "The type of a core field cannot change."));
                }
            }
            else if (earlierFields[field.Key].Any(earlier => !FieldShape.SameShape(earlier, field)))
            {
                errors.Add(new FieldError(path.Property("type"), TypeChangeMessage));
            }
        }

        return errors;
    }
}
