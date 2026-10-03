using Vitals.Core.Fields;

namespace Vitals.Core.Templates;

/// <summary>Checks shared by template fields and record-only fields.</summary>
public static class FieldDefinitionRules
{
    public static IEnumerable<FieldError> Validate(
        FieldDefinition field,
        FieldPath path,
        IReadOnlySet<string> sectionKeys,
        FieldTypeRegistry registry,
        bool allowUnknownType = false)
    {
        if (!KeyRules.IsValid(field.Key))
        {
            yield return new FieldError(path.Property("key"), KeyRules.InvalidMessage);
        }

        if (string.IsNullOrWhiteSpace(field.Label))
        {
            yield return new FieldError(path.Property("label"), "Enter a label.");
        }

        if (!sectionKeys.Contains(field.Section))
        {
            yield return new FieldError(path.Property("section"), "Choose an existing section.");
        }

        if (string.IsNullOrWhiteSpace(field.Type))
        {
            yield return new FieldError(path.Property("type"), "Choose a field type.");
        }
        else if (registry.TryGet(field.Type, out var type))
        {
            foreach (var error in type.ValidateSettings(field.Settings, path.Property("settings")))
            {
                yield return error;
            }
        }
        else if (!allowUnknownType)
        {
            yield return new FieldError(path.Property("type"), $"Unknown field type '{field.Type}'.");
        }
    }
}
