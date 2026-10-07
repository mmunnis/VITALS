using System.Text.Json.Nodes;
using Vitals.Core.Export;

namespace Vitals.Core.Fields.Types;

public sealed class HostNameFieldType : FieldTypeBase<NoSettings>
{
    public override string Key => "hostName";

    public override string DisplayName => "Host name";

    public override string Description => "A server or DNS name, such as app01.corp.example.org.";

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition) => NormalizeString(value);

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        var s = JsonRead.String(value);
        if (s is null)
        {
            yield return Error(path, "Expected text.");
        }
        else if (!Validators.IsHostName(s))
        {
            yield return Error(path, $"{s} is not a valid host name.");
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => !string.IsNullOrWhiteSpace(JsonRead.String(value));

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition)
    {
        if (JsonRead.String(value) is { Length: > 0 } s)
        {
            yield return new SearchText(s, SearchWeight.Short);
        }
    }

    public override IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition definition)
    {
        if (JsonRead.String(value) is { Length: > 0 } s)
        {
            yield return IndexTerm.Of(IndexTermKind.Host, s);
        }
    }

    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context) =>
        ExportValues.Row(definition.Label, ExportValues.Text(JsonRead.String(value), TextStyle.Mono));
}
