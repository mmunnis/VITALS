using Vitals.Core.Fields;
using Vitals.Core.Records;

namespace Vitals.Core.Templates;

/// <param name="RenamedKeys">old key → new key; the caller re-keys SecretValues rows in the same transaction.</param>
public sealed record UpgradeResult(RecordDocument Document, IReadOnlyDictionary<string, string> RenamedKeys);

/// <summary>Moves a record from one template version to another without losing data (spec 4.3).</summary>
public static class TemplateUpgrader
{
    public const string RenameSuffix = "Record";

    public static UpgradeResult Upgrade(RecordDocument document, TemplateDefinition from, TemplateDefinition to)
    {
        var result = document.Clone();
        var fromTemplate = CoreFields.WithCore(from);
        var toTemplate = CoreFields.WithCore(to);

        // Stored JSON may hold null entries or null keys; they are skipped, never thrown on.
        var fromFields = fromTemplate.Fields.Where(f => f?.Key is not null).ToList();
        var toFields = new Dictionary<string, FieldDefinition>(StringComparer.Ordinal);
        foreach (var field in toTemplate.Fields.Where(f => f?.Key is not null))
        {
            toFields.TryAdd(field.Key, field);
        }

        var toSectionKeys = toTemplate.Sections.Where(s => s?.Key is not null).Select(s => s.Key).ToHashSet(StringComparer.Ordinal);
        var renamed = new Dictionary<string, string>(StringComparer.Ordinal);
        var taken = new HashSet<string>(
            toFields.Keys.Concat(fromFields.Select(f => f.Key)).Concat(result.ExtraFields.Where(f => f?.Key is not null).Select(f => f.Key)),
            StringComparer.Ordinal);

        foreach (var extra in result.ExtraFields.Where(f => f?.Key is not null).ToList())
        {
            if (!toFields.TryGetValue(extra.Key, out var target))
            {
                continue;
            }

            if (FieldShape.SameShape(extra, target))
            {
                result.ExtraFields.Remove(extra);
            }
            else if (CanRename(extra))
            {
                result.ExtraFields.Remove(extra);
                Rename(extra);
            }
        }

        foreach (var old in fromFields)
        {
            var hasValue = result.Values[old.Key] is not null;
            if (!toFields.TryGetValue(old.Key, out var target))
            {
                if (hasValue && !result.ExtraFields.Any(f => f?.Key == old.Key))
                {
                    result.ExtraFields.Add(old);
                    EnsureSection(old.Section);
                }

                continue;
            }

            if (hasValue && !FieldShape.SameShape(old, target) && CanRename(old))
            {
                Rename(old);
            }
        }

        // A section the new version adds as a template section replaces the record's own section of that key
        // (sections hold no values; their fields simply land in the template section).
        result.ExtraSections.RemoveAll(s => s?.Key is not null && toSectionKeys.Contains(s.Key));

        // Every record-only field must point at a section that exists, including after the new version removes its section.
        foreach (var extra in result.ExtraFields.ToList())
        {
            if (extra is not null)
            {
                EnsureSection(extra.Section);
            }
        }

        return new UpgradeResult(result.Clone(), renamed);

        // Keys reaching here come from validated definitions. If a stored key is somehow invalid,
        // MakeUnique would throw, so such a field is left as-is rather than renamed.
        static bool CanRename(FieldDefinition field) => KeyRules.IsValid(field.Key);

        void Rename(FieldDefinition field)
        {
            var newKey = KeyRules.MakeUnique(field.Key, RenameSuffix, taken);
            taken.Add(newKey);
            var value = result.Values[field.Key];
            result.Values.Remove(field.Key);
            if (value is not null)
            {
                result.Values[newKey] = value;
            }

            result.ExtraFields.Add(field with { Key = newKey });
            EnsureSection(field.Section);
            renamed[field.Key] = newKey;
        }

        void EnsureSection(string? key)
        {
            if (key is null || toSectionKeys.Contains(key) || result.ExtraSections.Any(s => s?.Key == key))
            {
                return;
            }

            result.ExtraSections.Add(
                fromTemplate.Sections.FirstOrDefault(s => s?.Key == key)
                ?? document.ExtraSections.FirstOrDefault(s => s?.Key == key)
                ?? new SectionDefinition { Key = key, Title = key, Order = 1000 });
        }
    }
}
