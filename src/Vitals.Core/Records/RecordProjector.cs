using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;
using Vitals.Core.Templates;

namespace Vitals.Core.Records;

public sealed record FieldIndexTerm(string FieldKey, IndexTermKind Kind, string Value);

public sealed record FieldSearchText(string FieldKey, string FieldLabel, string Text, SearchWeight Weight);

/// <summary>A required field left empty, by its key and its label, in layout order.</summary>
public sealed record MissingField(string FieldKey, string Label);

/// <summary>
/// One of a record's support contacts (the core <c>supportContacts</c> list), in the list's order: its name, its email
/// address in lower case (invariant), and whether it is internal. A contact needs a name or an email to count.
/// </summary>
public sealed record SupportContact(string? Name, string? Email, bool IsInternal);

public sealed record RecordProjection(
    IReadOnlyList<WatchedDate> WatchedDates,
    IReadOnlyList<FieldIndexTerm> IndexTerms,
    IReadOnlyList<FieldSearchText> SearchTexts,
    IReadOnlyList<MissingField> MissingRequired,
    IReadOnlyList<SupportContact> SupportContacts);

/// <summary>
/// Extracts what automation needs from a saved document: ExpiryWatches and FieldIndex rows (Phase 2), search text
/// (sub-project 4), and for the dashboard (sub-project 5) the required fields left empty (the rule DocumentProcessor
/// reports as <c>missingRequired</c>) and the support contacts. Run it on a document that DocumentProcessor has already
/// normalized.
/// </summary>
public sealed class RecordProjector(FieldTypeRegistry registry)
{
    public RecordProjection Project(RecordDocument document, TemplateDefinition template)
    {
        var watched = new List<WatchedDate>();
        var terms = new List<FieldIndexTerm>();
        var texts = new List<FieldSearchText>();
        var missing = new List<MissingField>();

        foreach (var field in EffectiveLayout.Build(template, document).AllFields)
        {
            var definition = field.Definition;
            var value = document.Values[definition.Key];
            if (!registry.TryGet(definition.Type, out var type))
            {
                // A type this build doesn't know: a value is all it can tell.
                if (definition.Required && value is null)
                {
                    missing.Add(new MissingField(definition.Key, definition.Label));
                }

                continue;
            }

            if (definition.Required && !type.HasValue(value, definition))
            {
                missing.Add(new MissingField(definition.Key, definition.Label));
            }

            if (value is null)
            {
                continue;
            }

            watched.AddRange(type.GetWatchedDates(value, definition));
            terms.AddRange(type.GetIndexTerms(value, definition).Select(t => new FieldIndexTerm(definition.Key, t.Kind, t.Value)));
            texts.AddRange(type.GetSearchText(value, definition).Select(t => new FieldSearchText(definition.Key, definition.Label, t.Text, t.Weight)));
        }

        return new RecordProjection(watched, terms.Distinct().ToList(), texts, missing, Contacts(document));
    }

    /// <summary>The core support contacts list, as written: each contact with a name or an email, in order.</summary>
    private static List<SupportContact> Contacts(RecordDocument document) =>
        (document.Values[CoreFields.SupportContacts] as JsonArray ?? [])
            .Select(c => new SupportContact(
                ObjectValue.Str(c, "name")?.Trim() is { Length: > 0 } name ? name : null,
                ObjectValue.Str(c, "email")?.Trim() is { Length: > 0 } email ? email.ToLowerInvariant() : null,
                ContactFieldType.IsInternal(c)))
            .Where(c => c.Name is not null || c.Email is not null)
            .ToList();
}
