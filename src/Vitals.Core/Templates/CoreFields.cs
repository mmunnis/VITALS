using System.Text.Json.Nodes;
using Vitals.Core.Fields;

namespace Vitals.Core.Templates;

/// <summary>
/// Sections and fields every template has (spec 4.2). Templates may override label, help, order,
/// required and pinned for core fields, but never their type or section. Their settings stay the core ones, except
/// that a re-declared core list of the same item type keeps its own item settings: a template chooses the server
/// columns of its environments (sub-project 2 spec 3a). Any other list setting a template re-declares is checked by the
/// validator and then left out.
/// </summary>
public static class CoreFields
{
    public const string LongDescription = "longDescription";
    public const string Environments = "environments";
    public const string SupportContacts = "supportContacts";

    public const string OverviewSection = "overview";
    public const string EnvironmentsSection = "environments";
    public const string SupportContactsSection = "supportContacts";

    public static IReadOnlyList<SectionDefinition> CreateSections() =>
    [
        new SectionDefinition { Key = OverviewSection, Title = "Overview", Order = 10 },
        new SectionDefinition { Key = EnvironmentsSection, Title = "Environments", Order = 20 },
        new SectionDefinition { Key = SupportContactsSection, Title = "Support contacts", Order = 30 },
    ];

    public static IReadOnlyList<FieldDefinition> CreateFields() =>
    [
        new FieldDefinition { Key = LongDescription, Section = OverviewSection, Label = "Long description", Type = "richText", Order = 10 },
        new FieldDefinition { Key = Environments, Section = EnvironmentsSection, Label = "Servers", Type = "list", Settings = new JsonObject { ["itemType"] = "server" }, Order = 10 },
        new FieldDefinition { Key = SupportContacts, Section = SupportContactsSection, Label = "Support contacts", Type = "list", Settings = new JsonObject { ["itemType"] = "contact" }, Order = 10 },
    ];

    public static TemplateDefinition WithCore(TemplateDefinition template)
    {
        var sections = (template.Sections ?? []).Where(s => s is not null).ToList();
        foreach (var core in CreateSections())
        {
            if (!sections.Any(s => s.Key == core.Key))
            {
                sections.Add(core);
            }
        }

        var coreFields = CreateFields().ToDictionary(f => f.Key, StringComparer.Ordinal);
        var fields = new List<FieldDefinition>();
        foreach (var field in template.Fields ?? [])
        {
            if (field is null)
            {
                continue;
            }

            fields.Add(field.Key is { } key && coreFields.Remove(key, out var core)
                ? core with { Label = field.Label, Help = field.Help, Order = field.Order, Required = field.Required, Pinned = field.Pinned, Settings = SettingsOf(core, field) }
                : field);
        }

        fields.AddRange(CreateFields().Where(f => coreFields.ContainsKey(f.Key)));
        return new TemplateDefinition { Sections = sections, Fields = fields };
    }

    /// <summary>The core settings, with the declared item settings when the declaration keeps the core shape.</summary>
    private static JsonObject? SettingsOf(FieldDefinition core, FieldDefinition declared) =>
        declared.Settings?["itemSettings"] is JsonObject itemSettings && FieldShape.SameShape(core, declared)
            ? new JsonObject { ["itemType"] = core.Settings?["itemType"]?.DeepClone(), ["itemSettings"] = itemSettings.DeepClone() }
            : core.Settings;
}
