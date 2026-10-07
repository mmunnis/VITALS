using System.Text.Json.Nodes;
using Vitals.Core.Export;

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

    /// <summary>One contact: the name and role, then phone, email and directory link.</summary>
    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context)
    {
        if (ObjectValue.Str(value, "name") is not { Length: > 0 } name)
        {
            return [];
        }

        List<ExportInline> who = [new TextRun(name, TextStyle.Bold)];
        if (ObjectValue.Str(value, "role") is { Length: > 0 } role)
        {
            who.Add(new TextRun($" · {role}", TextStyle.Muted));
        }

        var reach = new List<ExportInline>();
        foreach (var part in new[] { Phone(value), Reach(value) }.Where(p => p is not null))
        {
            if (reach.Count > 0)
            {
                reach.Add(new TextRun(" · "));
            }

            reach.Add(part!);
        }

        return ExportValues.Row(definition.Label, ExportValues.Lines([who, reach]));
    }

    /// <summary>A list of contacts as the sample's table: name (internal or external), role, phone, and email or portal.</summary>
    public static TableBlock Table(IEnumerable<JsonNode?> contacts) => new(
        [new ExportColumn("Name"), new ExportColumn("Role"), new ExportColumn("Phone", ColumnWidth.Phone), new ExportColumn("Email or portal")],
        contacts
            .Where(c => ObjectValue.Str(c, "name") is { Length: > 0 })
            .Select(c => (ExportRow)new ExportDataRow(
            [
                [new TextRun(ObjectValue.Str(c, "name")!, TextStyle.Bold), LineBreak.Instance, new TextRun(IsInternal(c) ? "Internal" : "External", TextStyle.Muted)],
                ExportValues.Text(ObjectValue.Str(c, "role")),
                Phone(c) is { } phone ? [phone] : [],
                Reach(c) is { } reach ? [reach] : [],
            ]))
            .ToList());

    /// <summary>Whether the contact works for the organization (the panel's "Internal"; "External" otherwise).</summary>
    public static bool IsInternal(JsonNode? contact) => contact is JsonObject o && o["isInternal"] is JsonValue flag && JsonRead.IsBoolean(flag) && flag.GetValue<bool>();

    private static TextRun? Phone(JsonNode? contact) => ObjectValue.Str(contact, "phone") is { Length: > 0 } phone ? new TextRun(phone, TextStyle.Mono) : null;

    /// <summary>The email as a mailto link, or else the directory or portal address as a link named by its host.</summary>
    public static ExportInline? Reach(JsonNode? contact)
    {
        if (ObjectValue.Str(contact, "email") is { Length: > 0 } email)
        {
            return ExportValues.Link($"mailto:{email}", email);
        }

        if (ObjectValue.Str(contact, "directoryUrl") is { Length: > 0 } url)
        {
            var text = Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.AbsolutePath == "/" && uri.Query.Length == 0 ? uri.Host : url;
            return ExportValues.Link(url, text);
        }

        return null;
    }
}
