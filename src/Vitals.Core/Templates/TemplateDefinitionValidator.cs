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
        for (var i = 0; i < definition.Sections.Count; i++)
        {
            var section = definition.Sections[i];
            var path = FieldPath.Root("sections").Index(i);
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

        for (var i = 0; i < definition.Fields.Count; i++)
        {
            var field = definition.Fields[i];
            var path = FieldPath.Root("fields").Index(i);
            errors.AddRange(FieldDefinitionRules.Validate(field, path, sectionKeys, registry));

            if (KeyRules.IsValid(field.Key) && !fieldKeys.Add(field.Key))
            {
                errors.Add(new FieldError(path.Property("key"), "Two fields share this key."));
            }

            if (coreFields.TryGetValue(field.Key, out var core) && !FieldShape.SameShape(core, field))
            {
                errors.Add(new FieldError(path.Property("type"), "The type of a core field cannot change."));
            }
            else if (earlierFields[field.Key].Any(earlier => !FieldShape.SameShape(earlier, field)))
            {
                errors.Add(new FieldError(path.Property("type"), TypeChangeMessage));
            }
        }

        return errors;
    }
}
