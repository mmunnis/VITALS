using System.Text.Json.Nodes;
using Vitals.Core.Export;

namespace Vitals.Core.Fields.Types;

public sealed class DateSettings
{
    /// <summary>Watched dates appear on the dashboard and in reminders.</summary>
    public bool Watch { get; init; }
}

public sealed class DateFieldType : FieldTypeBase<DateSettings>
{
    public override string Key => "date";

    public override string DisplayName => "Date";

    public override string Description => "A calendar date. Watched dates appear on the dashboard and in reminders.";

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition) => NormalizeString(value);

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is not null && !Validators.TryParseDate(JsonRead.String(value), out _))
        {
            yield return Error(path, Validators.DateMessage);
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => Validators.TryParseDate(JsonRead.String(value), out _);

    public override IEnumerable<WatchedDate> GetWatchedDates(JsonNode? value, FieldDefinition definition)
    {
        if (SettingsOf(definition).Watch && Validators.TryParseDate(JsonRead.String(value), out var date))
        {
            yield return new WatchedDate(definition.Key, null, WatchKind.Date, definition.Label, date);
        }
    }

    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context) =>
        Validators.TryParseDate(JsonRead.String(value), out var date) ? ExportValues.Row(definition.Label, [new TextRun(ExportText.Day(date))]) : [];
}
