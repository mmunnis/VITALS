using System.Text.Json.Nodes;
using Vitals.Core.Export;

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

    /// <summary>
    /// A card of the secret's metadata, only when sensitive fields are included. The value is never read: the
    /// <c>Value</c> row says whether one is stored (<c>hasStoredValue</c> in the record's read values).
    /// </summary>
    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context)
    {
        if (!context.IncludeSensitive || ObjectValue.Str(value, "name") is not { Length: > 0 } name)
        {
            return [];
        }

        var rows = new List<KeyValueRow>();
        AddRow(rows, "Used by", ObjectValue.Str(value, "usedBy"), TextStyle.None);
        AddRow(rows, "Location", ObjectValue.Str(value, "location"), TextStyle.Mono);
        AddRow(rows, "Owner", ObjectValue.Str(value, "owner"), TextStyle.None);
        var expires = ExpiryRow(ObjectValue.Str(value, "expiresOn"), context.Today, rows);
        var stored = value is JsonObject secret && secret[Records.SecretSlots.HasStoredValueProperty] is JsonValue flag && JsonRead.IsBoolean(flag) && flag.GetValue<bool>();
        rows.Add(new KeyValueRow("Value", [new ValueSlotBlock(stored)]));
        return [new CardBlock(CardKind.Secret, name, rows) { Tag = expires is { } day ? ExpiryTag.For(day, context.Today) : null }];
    }

    internal static void AddRow(List<KeyValueRow> rows, string label, string? text, TextStyle style)
    {
        if (ExportValues.Text(text, style) is { Count: > 0 } inlines)
        {
            rows.Add(new KeyValueRow(label, [new ParagraphBlock(inlines)]));
        }
    }

    /// <summary>Adds "Expires: Oct 15, 2026", with "12 days after this export" when that is within 30 days or past, and returns the date.</summary>
    internal static DateOnly? ExpiryRow(string? expiresOn, DateOnly today, List<KeyValueRow> rows)
    {
        if (!Validators.TryParseDate(expiresOn, out var date))
        {
            return null;
        }

        var days = date.DayNumber - today.DayNumber;
        var note = days switch
        {
            0 => "the day of this export",
            > 30 => null,
            > 0 => $"{ExportText.Days(days)} after this export",
            _ => $"{ExportText.Days(-days)} before this export",
        };
        rows.Add(new KeyValueRow("Expires", [new ParagraphBlock([new TextRun(ExportText.Day(date))])], note));
        return date;
    }
}
