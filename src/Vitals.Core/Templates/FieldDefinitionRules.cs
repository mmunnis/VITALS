using Vitals.Core.Fields;

namespace Vitals.Core.Templates;

/// <summary>Checks shared by template fields and record-only fields.</summary>
public static class FieldDefinitionRules
{
    /// <param name="allowUnknownType">True for a definition the stored record already had: an unregistered type is then not an error.</param>
    /// <param name="validateSettings">False skips the type's settings check, for a stored definition this build cannot fully understand.</param>
    public static IEnumerable<FieldError> Validate(
        FieldDefinition field,
        FieldPath path,
        IReadOnlySet<string> sectionKeys,
        FieldTypeRegistry registry,
        bool allowUnknownType = false,
        bool validateSettings = true)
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
            if (!validateSettings)
            {
                yield break;
            }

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
