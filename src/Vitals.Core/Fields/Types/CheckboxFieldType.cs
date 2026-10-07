using System.Text.Json.Nodes;
using Vitals.Core.Export;

namespace Vitals.Core.Fields.Types;

public sealed class CheckboxFieldType : FieldTypeBase<NoSettings>
{
    public override string Key => "checkbox";

    public override string DisplayName => "Checkbox";

    public override string Description => "A yes-or-no value.";

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is not null && !JsonRead.IsBoolean(value))
        {
            yield return Error(path, "Expected true or false.");
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => JsonRead.IsBoolean(value);

    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context) =>
        JsonRead.IsBoolean(value) ? ExportValues.Row(definition.Label, [new TextRun(value!.GetValue<bool>() ? "Yes" : "No")]) : [];
}
