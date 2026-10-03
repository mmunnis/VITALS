using System.Text.Json.Nodes;

namespace Vitals.Core.Fields.Types;

/// <summary>
/// Value: { id, name, usedBy, location, owner, expiresOn }. The secret itself is never in the document;
/// stored values live in the encrypted SecretValues table, and hasStoredValue exists only in read models.
/// </summary>
public sealed class SecretFieldType : FieldTypeBase<NoSettings>
{
    private static readonly string[] Strings = ["name", "usedBy", "location", "owner", "expiresOn"];

    public override string Key => "secret";

    public override string DisplayName => "Secret";

    public override string Description => "A password, key or token: where it is used, where it lives and when it expires.";

    public override bool IsSensitive => true;

    public override bool IsScalar => false;

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition) => ObjectValue.Normalize(value, Strings);

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        if (value is not JsonObject secret)
        {
            yield return Error(path, "Expected a secret.");
            yield break;
        }

        foreach (var error in ObjectValue.WrongTypeErrors(secret, Strings, path))
        {
            yield return error;
        }

        foreach (var error in ObjectValue.LengthErrors(secret, Strings, [], path))
        {
            yield return error;
        }

        if (secret["name"] is null)
        {
            yield return Error(path.Property("name"), "Enter a name for this secret.");
        }

        if (JsonRead.String(secret["expiresOn"]) is { } expires && !Validators.TryParseDate(expires, out _))
        {
            yield return Error(path.Property("expiresOn"), Validators.DateMessage);
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => !string.IsNullOrWhiteSpace(ObjectValue.Str(value, "name"));

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition) => ObjectValue.Short(value, "name", "usedBy", "location");

    public override IEnumerable<WatchedDate> GetWatchedDates(JsonNode? value, FieldDefinition definition)
    {
        if (Validators.TryParseDate(ObjectValue.Str(value, "expiresOn"), out var date))
        {
            yield return new WatchedDate(definition.Key, ObjectValue.IdOf(value), WatchKind.Secret, ObjectValue.Str(value, "name") ?? definition.Label, date);
        }
    }
}
