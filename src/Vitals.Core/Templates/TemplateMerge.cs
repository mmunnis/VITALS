using System.Text.Json.Nodes;
using Vitals.Core.Fields;

namespace Vitals.Core.Templates;

/// <summary>What a newer version did to a field or section the draft has too.</summary>
public enum MergeChange
{
    Added,
    Removed,
    Changed,
}

/// <summary>
/// One field or section the newer version changed, and what bringing it into the draft did (the admin screens spec 4.6,
/// choice 2). <see cref="TheirParts"/> are the parts they changed ("label", "help", "settings.min"); <see cref="Kept"/>
/// the ones the draft changed too, where the draft's stays. <see cref="KeptAll"/> says the draft kept the whole thing as it
/// is: a field they removed that the draft changed, or one the draft removed that they changed.
/// </summary>
public sealed record MergeNote(string Key, bool IsSection, MergeChange Change, IReadOnlyList<string> TheirParts, IReadOnlyList<string> Kept, bool KeptAll);

/// <param name="Definition">The draft with the newer version brought in.</param>
/// <param name="Notes">Everything the newer version changed, in its order.</param>
public sealed record MergeResult(TemplateDefinition Definition, IReadOnlyList<MergeNote> Notes);

/// <summary>
/// Brings a version published since a draft was started into the draft: a three-way merge of the version the draft
/// started from (<c>base</c>), the newer version (<c>theirs</c>) and the draft (<c>mine</c>), part by part. What only they
/// changed is taken; what only the draft changed stays; where both changed the same part (a label, a setting), the
/// draft's wins. A field they added is added; one they removed goes, unless the draft changed it. Sections the same way,
/// and a section a field still needs is kept. The core fields are filled in on all three first.
/// </summary>
public static class TemplateMerge
{
    public static MergeResult Merge(TemplateDefinition @base, TemplateDefinition theirs, TemplateDefinition mine)
    {
        var b = CoreFields.WithCore(@base);
        var t = CoreFields.WithCore(theirs);
        var m = CoreFields.WithCore(mine);
        var notes = new List<MergeNote>();

        var sections = MergeItems(
            Index(b.Sections, s => s.Key),
            Index(t.Sections, s => s.Key),
            Index(m.Sections, s => s.Key),
            SectionParts,
            (key, parts) => new SectionDefinition { Key = key, Title = (string)parts["title"]!, Order = (int)parts["order"]! },
            isSection: true,
            notes);
        var fields = MergeItems(
            Index(b.Fields, f => f.Key),
            Index(t.Fields, f => f.Key),
            Index(m.Fields, f => f.Key),
            FieldParts,
            BuildField,
            isSection: false,
            notes);

        // A field needs its section: one the draft removed, or never had, comes back from their version (or the base).
        foreach (var key in fields.Select(f => f.Section).Distinct(StringComparer.Ordinal).ToList())
        {
            if (!sections.Any(s => s.Key == key)
                && (t.Sections.FirstOrDefault(s => s.Key == key) ?? b.Sections.FirstOrDefault(s => s.Key == key)) is { } needed)
            {
                sections.Add(needed);
            }
        }

        return new MergeResult(new TemplateDefinition { Sections = sections, Fields = fields }, notes);
    }

    private static Dictionary<string, T> Index<T>(IReadOnlyList<T> items, Func<T, string?> key)
        where T : class
    {
        var index = new Dictionary<string, T>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            if (item is not null && key(item) is { } k)
            {
                index.TryAdd(k, item);
            }
        }

        return index;
    }

    /// <summary>
    /// Merges items by key: the draft's in its order, then the ones only they added, in theirs. Each item is taken apart
    /// into named parts (a field's settings one part per setting), merged part by part, and put back together.
    /// </summary>
    private static List<T> MergeItems<T>(
        Dictionary<string, T> b,
        Dictionary<string, T> t,
        Dictionary<string, T> m,
        Func<T, Dictionary<string, JsonNode?>> parts,
        Func<string, Dictionary<string, JsonNode?>, T> build,
        bool isSection,
        List<MergeNote> notes)
        where T : class
    {
        var merged = new List<T>();
        foreach (var key in m.Keys.Concat(t.Keys.Where(k => !m.ContainsKey(k))).ToList())
        {
            b.TryGetValue(key, out var bi);
            t.TryGetValue(key, out var ti);
            m.TryGetValue(key, out var mi);
            switch (bi, ti, mi)
            {
                case ({ }, { }, { }):
                {
                    var (result, theirParts, kept) = MergeParts(parts(bi), parts(ti), parts(mi));
                    merged.Add(build(key, result));
                    if (theirParts.Count > 0)
                    {
                        notes.Add(new MergeNote(key, isSection, MergeChange.Changed, theirParts, kept, false));
                    }

                    break;
                }

                case ({ }, null, { }):
                {
                    // They removed it: it goes, unless the draft changed it.
                    var changed = Differs(parts(bi), parts(mi)).Count > 0;
                    if (changed)
                    {
                        merged.Add(mi);
                    }

                    notes.Add(new MergeNote(key, isSection, MergeChange.Removed, [], [], changed));
                    break;
                }

                case ({ }, { }, null):
                {
                    // The draft removed it: it stays removed, even if they changed it.
                    var theirParts = Differs(parts(bi), parts(ti));
                    if (theirParts.Count > 0)
                    {
                        notes.Add(new MergeNote(key, isSection, MergeChange.Changed, theirParts, [], true));
                    }

                    break;
                }

                case (null, { }, { }):
                {
                    // Both added it: the draft's stays.
                    merged.Add(mi);
                    notes.Add(new MergeNote(key, isSection, MergeChange.Added, [], [], Differs(parts(ti), parts(mi)).Count > 0));
                    break;
                }

                case (null, { }, null):
                    merged.Add(ti);
                    notes.Add(new MergeNote(key, isSection, MergeChange.Added, [], [], false));
                    break;

                case (_, null, { }):
                    merged.Add(mi);
                    break;
            }
        }

        // Removed by both: nothing to merge, but their removal is noted.
        foreach (var key in b.Keys.Where(k => !t.ContainsKey(k) && !m.ContainsKey(k)))
        {
            notes.Add(new MergeNote(key, isSection, MergeChange.Removed, [], [], false));
        }

        return merged;
    }

    private static (Dictionary<string, JsonNode?> Result, List<string> TheirParts, List<string> Kept) MergeParts(
        Dictionary<string, JsonNode?> b,
        Dictionary<string, JsonNode?> t,
        Dictionary<string, JsonNode?> m)
    {
        var result = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        var theirParts = new List<string>();
        var kept = new List<string>();
        foreach (var name in m.Keys.Concat(t.Keys).Concat(b.Keys).Distinct(StringComparer.Ordinal))
        {
            var bv = b.GetValueOrDefault(name);
            var tv = t.GetValueOrDefault(name);
            var mv = m.GetValueOrDefault(name);
            var theyChanged = !JsonNode.DeepEquals(bv, tv);
            var draftChanged = !JsonNode.DeepEquals(bv, mv);
            if (theyChanged)
            {
                theirParts.Add(name);
            }

            if (theyChanged && draftChanged && !JsonNode.DeepEquals(tv, mv))
            {
                kept.Add(name);
            }

            result[name] = (theyChanged && !draftChanged ? tv : mv)?.DeepClone();
        }

        return (result, theirParts, kept);
    }

    private static List<string> Differs(Dictionary<string, JsonNode?> a, Dictionary<string, JsonNode?> b) =>
        a.Keys.Concat(b.Keys).Distinct(StringComparer.Ordinal).Where(name => !JsonNode.DeepEquals(a.GetValueOrDefault(name), b.GetValueOrDefault(name))).ToList();

    private static Dictionary<string, JsonNode?> SectionParts(SectionDefinition s) => new(StringComparer.Ordinal)
    {
        ["title"] = s.Title,
        ["order"] = s.Order,
    };

    /// <summary>A field's parts: its own, and one per setting ("settings.min"), so two people can change different settings.</summary>
    private static Dictionary<string, JsonNode?> FieldParts(FieldDefinition f)
    {
        var parts = new Dictionary<string, JsonNode?>(StringComparer.Ordinal)
        {
            ["section"] = f.Section,
            ["label"] = f.Label,
            ["type"] = f.Type,
            ["help"] = f.Help,
            ["required"] = f.Required,
            ["order"] = f.Order,
            ["pinned"] = f.Pinned,
        };
        foreach (var (name, value) in f.Settings ?? [])
        {
            parts[$"settings.{name}"] = value?.DeepClone();
        }

        return parts;
    }

    /// <summary>A field from its parts; a setting merged away (null) is left out, and no settings at all is null.</summary>
    private static FieldDefinition BuildField(string key, Dictionary<string, JsonNode?> parts)
    {
        JsonObject? settings = null;
        foreach (var (name, value) in parts.Where(p => p.Key.StartsWith("settings.", StringComparison.Ordinal) && p.Value is not null))
        {
            settings ??= [];
            settings[name["settings.".Length..]] = value?.DeepClone();
        }

        return new FieldDefinition
        {
            Key = key,
            Section = (string)parts["section"]!,
            Label = (string)parts["label"]!,
            Type = (string)parts["type"]!,
            Help = (string?)parts["help"],
            Required = (bool)parts["required"]!,
            Order = (int)parts["order"]!,
            Pinned = (bool)parts["pinned"]!,
            Settings = settings,
        };
    }
}
