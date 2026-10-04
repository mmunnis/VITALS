using Vitals.Core.Fields;
using Vitals.Core.Templates;

namespace Vitals.Core.Records;

public sealed record FieldIndexTerm(string FieldKey, IndexTermKind Kind, string Value);

public sealed record FieldSearchText(string FieldKey, string FieldLabel, string Text, SearchWeight Weight);

public sealed record RecordProjection(
    IReadOnlyList<WatchedDate> WatchedDates,
    IReadOnlyList<FieldIndexTerm> IndexTerms,
    IReadOnlyList<FieldSearchText> SearchTexts);

/// <summary>
/// Extracts what automation needs from a saved document: ExpiryWatches and FieldIndex rows (Phase 2)
/// and search text (sub-project 4). Run it on a document that DocumentProcessor has already normalized.
/// </summary>
public sealed class RecordProjector(FieldTypeRegistry registry)
{
    public RecordProjection Project(RecordDocument document, TemplateDefinition template)
    {
        var watched = new List<WatchedDate>();
        var terms = new List<FieldIndexTerm>();
        var texts = new List<FieldSearchText>();

        foreach (var field in EffectiveLayout.Build(template, document).AllFields)
        {
            var definition = field.Definition;
            var value = document.Values[definition.Key];
            if (value is null || !registry.TryGet(definition.Type, out var type))
            {
                continue;
            }

            watched.AddRange(type.GetWatchedDates(value, definition));
            terms.AddRange(type.GetIndexTerms(value, definition).Select(t => new FieldIndexTerm(definition.Key, t.Kind, t.Value)));
            texts.AddRange(type.GetSearchText(value, definition).Select(t => new FieldSearchText(definition.Key, definition.Label, t.Text, t.Weight)));
        }

        return new RecordProjection(watched, terms.Distinct().ToList(), texts);
    }
}
