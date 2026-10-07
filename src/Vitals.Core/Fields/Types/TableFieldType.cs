using System.Text.Json.Nodes;
using Vitals.Core.Export;

namespace Vitals.Core.Fields.Types;

public sealed class TableColumn
{
    public string Key { get; init; } = "";

    public string Label { get; init; } = "";

    public string? Type { get; init; }

    public JsonObject? Settings { get; init; }
}

public sealed class TableSettings
{
    public List<TableColumn?> Columns { get; init; } = [];
}

/// <summary>Rows of typed cells. Value: [{ id, &lt;columnKey&gt;: value… }]. Columns must be scalar types.</summary>
public sealed class TableFieldType(FieldTypeRegistry registry) : FieldTypeBase<TableSettings>
{
    public override string Key => "table";

    public override string DisplayName => "Table";

    public override string Description => "Rows with typed columns, such as a table of ports.";

    public override bool IsScalar => false;

    public override JsonNode? Normalize(JsonNode? value, FieldDefinition definition)
    {
        if (value is not JsonArray array)
        {
            return value?.DeepClone();
        }

        if (Columns(definition) is not { } columns)
        {
            // Unreadable settings: keep the rows as they are, but an empty table is simply no value.
            return array.Count == 0 ? null : value.DeepClone();
        }

        var result = new JsonArray();
        foreach (var element in array)
        {
            if (element is null)
            {
                continue;
            }

            if (element is not JsonObject row)
            {
                result.Add(element.DeepClone());
                continue;
            }

            var normalized = new JsonObject();
            foreach (var column in columns)
            {
                // A column type this build does not know keeps its raw cell, so saving never deletes data.
                var cell = column.Type is { } type ? type.Normalize(row[column.Column.Key], column.Definition) : row[column.Column.Key]?.DeepClone();
                if (cell is not null)
                {
                    normalized[column.Column.Key] = cell;
                }
            }

            if (normalized.Count > 0)
            {
                normalized[ObjectValue.IdProperty] = (JsonRead.Guid(row[ObjectValue.IdProperty]) ?? Guid.NewGuid()).ToString();
                result.Add(normalized);
            }
        }

        return result.Count == 0 ? null : result;
    }

    public override IEnumerable<FieldError> Validate(JsonNode? value, FieldDefinition definition, FieldPath path, IFieldValidationContext context)
    {
        if (value is null)
        {
            yield break;
        }

        if (value is not JsonArray array)
        {
            yield return Error(path, "Expected a table.");
            yield break;
        }

        if (Columns(definition) is not { } columns)
        {
            yield return Error(path, "This table's columns are not configured.");
            yield break;
        }

        var seen = new HashSet<Guid>();
        for (var i = 0; i < array.Count; i++)
        {
            if (array[i] is not JsonObject row)
            {
                yield return Error(path.Index(i), "Expected a row.");
                continue;
            }

            var id = JsonRead.Guid(row[ObjectValue.IdProperty]);
            var rowPath = id is { } rowId ? path.Item(rowId) : path.Index(i);
            if (id is { } duplicate && !seen.Add(duplicate))
            {
                yield return Error(rowPath, "Two rows share the same id.");
            }

            foreach (var column in columns)
            {
                if (column.Type is not { } type)
                {
                    continue;
                }

                foreach (var error in type.Validate(row[column.Column.Key], column.Definition, rowPath.Property(column.Column.Key), context))
                {
                    yield return error;
                }
            }
        }
    }

    public override bool HasValue(JsonNode? value, FieldDefinition definition) => value is JsonArray { Count: > 0 };

    /// <summary>A column of a type this build does not know makes the whole table read-only.</summary>
    public override bool Understands(FieldDefinition definition) =>
        !TryGetSettings(definition, out var settings)
        || !settings.Columns.Any(c => c is { Type: { } type } && !string.IsNullOrWhiteSpace(type) && !registry.TryGet(type, out _));

    public override IEnumerable<SearchText> GetSearchText(JsonNode? value, FieldDefinition definition) =>
        Cells(value, definition).SelectMany(c => c.Type.GetSearchText(c.Value, c.Definition));

    public override IEnumerable<WatchedDate> GetWatchedDates(JsonNode? value, FieldDefinition definition) =>
        Cells(value, definition).SelectMany(c => c.Type.GetWatchedDates(c.Value, c.Definition).Select(w => w with { ValueId = c.RowId }));

    public override IEnumerable<IndexTerm> GetIndexTerms(JsonNode? value, FieldDefinition definition) =>
        Cells(value, definition).SelectMany(c => c.Type.GetIndexTerms(c.Value, c.Definition));

    protected override IEnumerable<FieldError> ValidateParsedSettings(TableSettings settings, FieldPath path)
    {
        var columnsPath = path.Property("columns");
        if (settings.Columns.Count == 0)
        {
            yield return Error(columnsPath, "Add at least one column.");
            yield break;
        }

        var keys = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < settings.Columns.Count; i++)
        {
            var column = settings.Columns[i];
            var columnPath = columnsPath.Index(i);
            if (column is null)
            {
                yield return Error(columnPath, "Expected a column.");
                continue;
            }

            if (!KeyRules.IsValid(column.Key))
            {
                yield return Error(columnPath.Property("key"), KeyRules.InvalidMessage);
            }
            else if (column.Key == ObjectValue.IdProperty)
            {
                yield return Error(columnPath.Property("key"), "\"id\" is reserved.");
            }
            else if (!keys.Add(column.Key))
            {
                yield return Error(columnPath.Property("key"), "Two columns share this key.");
            }

            if (string.IsNullOrWhiteSpace(column.Label))
            {
                yield return Error(columnPath.Property("label"), "Enter a column label.");
            }

            if (string.IsNullOrWhiteSpace(column.Type))
            {
                yield return Error(columnPath.Property("type"), "Choose a column type.");
            }
            else if (!registry.TryGet(column.Type, out var type))
            {
                yield return Error(columnPath.Property("type"), $"Unknown field type '{column.Type}'.");
            }
            else if (!type.IsScalar)
            {
                yield return Error(columnPath.Property("type"), $"{type.DisplayName} cannot be used as a table column.");
            }
            else
            {
                foreach (var error in type.ValidateSettings(column.Settings, columnPath.Property("settings")))
                {
                    yield return error;
                }
            }
        }
    }

    /// <summary>
    /// Usable columns; Type is null when this build does not know the column type (its cells pass through untouched).
    /// Null when the settings cannot be read or hold no usable column, so callers keep the rows as they are.
    /// </summary>
    private List<(TableColumn Column, IFieldType? Type, FieldDefinition Definition)>? Columns(FieldDefinition definition)
    {
        if (!TryGetSettings(definition, out var settings))
        {
            return null;
        }

        var columns = new List<(TableColumn, IFieldType?, FieldDefinition)>();
        foreach (var column in settings.Columns)
        {
            if (column is null || string.IsNullOrWhiteSpace(column.Type) || string.IsNullOrEmpty(column.Key))
            {
                continue;
            }

            if (registry.TryGet(column.Type, out var type))
            {
                if (!type.IsScalar)
                {
                    continue;
                }
            }
            else
            {
                type = null;
            }

            columns.Add((column, type, definition with { Type = column.Type, Settings = column.Settings, Label = column.Label }));
        }

        return columns.Count == 0 ? null : columns;
    }

    private IEnumerable<(Guid? RowId, IFieldType Type, JsonNode? Value, FieldDefinition Definition)> Cells(JsonNode? value, FieldDefinition definition)
    {
        if (value is not JsonArray array)
        {
            yield break;
        }

        if (Columns(definition) is not { } columns)
        {
            yield break;
        }

        foreach (var row in array.OfType<JsonObject>())
        {
            var rowId = JsonRead.Guid(row[ObjectValue.IdProperty]);
            foreach (var column in columns)
            {
                if (column.Type is { } type)
                {
                    yield return (rowId, type, row[column.Column.Key], column.Definition);
                }
            }
        }
    }

    /// <summary>
    /// The field's label with its rows as a table under it, the column labels as headers; a column of a type this build
    /// doesn't know shows its JSON.
    /// </summary>
    public override IReadOnlyList<ExportBlock> Export(JsonNode? value, FieldDefinition definition, ExportContext context)
    {
        if (value is not JsonArray array || Columns(definition) is not { } columns)
        {
            return [];
        }

        var rows = array
            .OfType<JsonObject>()
            .Select(row => (ExportRow)new ExportDataRow(columns
                .Select(column => column.Type is { } type
                    ? ExportValues.InlinesOf(type.Export(row[column.Column.Key], column.Definition, context))
                    : row[column.Column.Key] is { } raw ? ExportValues.Text(raw.ToJsonString(), TextStyle.Mono) : [])
                .ToList()))
            .ToList();
        return rows.Count == 0 ? [] : [new KeyValueBlock([new KeyValueRow(definition.Label, [new TableBlock(columns.Select(c => new ExportColumn(c.Column.Label)).ToList(), rows)])])];
    }
}
