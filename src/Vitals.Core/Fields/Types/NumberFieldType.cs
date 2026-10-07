using System.Globalization;
using System.Text.Json.Nodes;
using Vitals.Core.Export;

namespace Vitals.Core.Fields.Types;

public sealed class NumberSettings
{
    public decimal? Min { get; init; }

    public decimal? Max { get; init; }
}

public sealed class NumberFieldType : FieldTypeBase<NumberSettings>
{
    public override string Key => "number";

    public override string DisplayName => "Number";

    public override string Description => "A whole or decimal number, with optional limits.";

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        if (JsonRead.Decimal(value) is not { } number)
        {
            yield return Error(path, "Expected a number.");
            yield break;
        }

        var settings = SettingsOf(definition);
        if (settings.Min is { } min && number < min)
        {
            yield return Error(path, $"Must be at least {min.ToString(CultureInfo.InvariantCulture)}.");
        }

        if (settings.Max is { } max && number > max)
        {
            yield return Error(path, $"Must be at most {max.ToString(CultureInfo.InvariantCulture)}.");
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => JsonRead.Decimal(value) is not null;

    protected override IEnumerable<FieldError> ValidateParsedSettings(NumberSettings settings, FieldPath path)
    {
        if (settings is { Min: { } min, Max: { } max } && min > max)
        {
            yield return Error(path.Property("min"), "The minimum must not be greater than the maximum.");
        }
    }

    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context) =>
        JsonRead.Decimal(value) is { } number ? ExportValues.Row(definition.Label, [new TextRun(ExportText.Number(number))]) : [];
}
