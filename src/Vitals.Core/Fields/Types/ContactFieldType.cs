using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;

/// <summary>Value: { id, name, role, phone, email, directoryUrl, isInternal }. Missing isInternal means external.</summary>
public sealed class ContactFieldType : FieldTypeBase<NoSettings>
{
    private static readonly string[] Strings = ["name", "role", "phone", "email", "directoryUrl"];

    public override string Key => "contact";

    public override string DisplayName => "Contact";

    public override string Description => "A person or team with role, phone, email, directory link and whether they are internal.";

    public override bool IsScalar => false;

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition) =>
        ObjectValue.Normalize(value, Strings, static (source, result) =>
        {
            if (source["isInternal"] is { } flag)
            {
                result["isInternal"] = flag.DeepClone();
            }

            return false;
        });

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        if (value is not JsonObject contact)
        {
            yield return Error(path, "Expected a contact.");
            yield break;
        }

        foreach (var error in ObjectValue.WrongTypeErrors(contact, Strings, path))
        {
            yield return error;
        }

        foreach (var error in ObjectValue.LengthErrors(contact, Strings, [], path))
        {
            yield return error;
        }

        if (contact["name"] is null)
        {
            yield return Error(path.Property("name"), "Enter a name for this contact.");
        }

        if (JsonRead.String(contact["email"]) is { } email && !Validators.IsEmail(email))
        {
            yield return Error(path.Property("email"), "Enter a valid email address.");
        }

        if (JsonRead.String(contact["directoryUrl"]) is { } url && !Validators.IsHttpUrl(url))
        {
            yield return Error(path.Property("directoryUrl"), Validators.HttpUrlMessage);
        }

        if (contact["isInternal"] is { } flag && !JsonRead.IsBoolean(flag))
        {
            yield return Error(path.Property("isInternal"), "Expected true or false.");
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => !string.IsNullOrWhiteSpace(ObjectValue.Str(value, "name"));

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition) => ObjectValue.Short(value, "name", "role", "email");
}
