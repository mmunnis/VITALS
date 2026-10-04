using Vitals.Core.Fields;
using Vitals.Core.Templates;

namespace Vitals.Core.Records;

public enum FieldSource
{
    Template,
    Record,
}

public sealed record EffectiveField(FieldDefinition Definition, FieldSource Source);

public sealed record EffectiveSection(SectionDefinition Section, FieldSource Source, IReadOnlyList<EffectiveField> Fields);

/// <summary>Template sections and fields (with core) plus the record's own, in display order.</summary>
public sealed class EffectiveLayout
{
    private readonly Dictionary<string, EffectiveField> _fields;

    private EffectiveLayout(IReadOnlyList<EffectiveSection> sections)
    {
        Sections = sections;
        _fields = sections.SelectMany(s => s.Fields).ToDictionary(f => f.Definition.Key, StringComparer.Ordinal);
    }

    public IReadOnlyList<EffectiveSection> Sections { get; }

    public IEnumerable<EffectiveField> AllFields => Sections.SelectMany(s => s.Fields);

    public static EffectiveLayout Build(TemplateDefinition template, RecordDocument document)
    {
        var withCore = CoreFields.WithCore(template);

        // First wins for repeated keys, as with fields; entries without a usable key are skipped.
        var usedSectionKeys = new HashSet<string>(StringComparer.Ordinal);
        var sections = withCore.Sections
            .Where(s => !string.IsNullOrWhiteSpace(s?.Key) && usedSectionKeys.Add(s.Key))
            .Select(s => (Definition: s, Source: FieldSource.Template))
            .ToList();
        foreach (var section in document.ExtraSections)
        {
            if (!string.IsNullOrWhiteSpace(section?.Key) && usedSectionKeys.Add(section.Key))
            {
                sections.Add((section, FieldSource.Record));
            }
        }

        var usedKeys = new HashSet<string>(StringComparer.Ordinal);
        var fields = withCore.Fields
            .Where(f => f?.Key is not null && usedKeys.Add(f.Key))
            .Select(f => new EffectiveField(f, FieldSource.Template))
            .ToList();
        foreach (var field in document.ExtraFields)
        {
            if (field?.Key is not null && usedKeys.Add(field.Key))
            {
                fields.Add(new EffectiveField(field, FieldSource.Record));
            }
        }

        var sectionKeys = sections.Select(s => s.Definition.Key).ToHashSet(StringComparer.Ordinal);
        var bySection = fields
            .GroupBy(f => sectionKeys.Contains(f.Definition.Section) ? f.Definition.Section : CoreFields.OverviewSection)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<EffectiveField>)g
                    .OrderBy(f => f.Definition.Order)
                    .ThenBy(f => f.Definition.Label, StringComparer.OrdinalIgnoreCase)
                    .ToList());

        var ordered = sections
            .OrderBy(s => s.Definition.Order)
            .ThenBy(s => s.Definition.Title, StringComparer.OrdinalIgnoreCase)
            .Select(s => new EffectiveSection(s.Definition, s.Source, bySection.GetValueOrDefault(s.Definition.Key) ?? []))
            .ToList();

        return new EffectiveLayout(ordered);
    }

    public EffectiveField? Find(string key) => _fields.GetValueOrDefault(key);
}
