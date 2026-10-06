using Vitals.Data.Entities;
using Vitals.Data.Knowledge;
using Vitals.Data.Lookups;
using Vitals.Data.Settings;

namespace Vitals.Data.Seeding;

/// <summary>A lookup code a reference-data version adds to its category.</summary>
public sealed record SeedLookup(string Category, LookupValue Value);

/// <summary>A setting a reference-data version adds, with its value as JSON text.</summary>
public sealed record SeedSetting(string Key, string Json);

/// <summary>A template a reference-data version adds, with its fixed id and its definition as JSON text.</summary>
public sealed record SeedTemplate(Guid Id, string Name, TemplateAppliesTo AppliesTo, string Description, string DefinitionJson);

/// <summary>
/// The items one reference-data version adds (spec 7). A version is applied once, when the database first sees it, and
/// only its own items are inserted. A later release that adds reference data appends a version with only the new items;
/// it never edits an earlier one.
/// </summary>
public sealed record ReferenceDataVersion(
    int Number,
    IReadOnlyList<SeedLookup> Lookups,
    IReadOnlyList<SeedSetting> Settings,
    IReadOnlyList<string> Counters,
    IReadOnlyList<SeedTemplate> Templates);

/// <summary>The reference data every VITALS database starts with (spec 4.2, 4.5 and 7).</summary>
public static class ReferenceData
{
    /// <summary>Version 1: the lookups of spec 4.5, the default settings, the knowledge-entry counter and the five templates.</summary>
    public static ReferenceDataVersion Version1 { get; } = new(
        1,
        [
            new(LookupCategories.SystemType, new LookupValue("Vended", "Vended", 10)),
            new(LookupCategories.SystemType, new LookupValue("Developed", "Developed", 20)),
            new(LookupCategories.SystemClass, new LookupValue("A", "A", 10, ReviewCycleDays: 90)),
            new(LookupCategories.SystemClass, new LookupValue("B", "B", 20, ReviewCycleDays: 180)),
            new(LookupCategories.SystemClass, new LookupValue("C", "C", 30, ReviewCycleDays: 365)),
            new(LookupCategories.SystemClass, new LookupValue("D", "D", 40, ReviewCycleDays: 365)),
            new(LookupCategories.Environment, new LookupValue("Development", "Development", 10)),
            new(LookupCategories.Environment, new LookupValue("Integration", "Integration", 20)),
            new(LookupCategories.Environment, new LookupValue("Production", "Production", 30)),
            new(LookupCategories.LinkType, new LookupValue("depends-on", "Depends on", 10, InverseLabel: "Required by")),
            new(LookupCategories.LinkType, new LookupValue("integrates-with", "Integrates with", 20, InverseLabel: "Integrated with")),
            new(LookupCategories.LinkType, new LookupValue("replaced-by", "Replaced by", 30, InverseLabel: "Replaces")),
        ],
        [
            new(SettingsService.DefaultReviewCycleDaysKey, "365"),
            new(SettingsService.ExpiryReminderWindowsKey, "[90,30,7]"),
        ],
        [KnowledgeEntryService.CounterName],
        [SeededTemplates.VendedSystem, SeededTemplates.DevelopedSystem, SeededTemplates.Interface, SeededTemplates.Integration, SeededTemplates.ScheduledJob]);

    /// <summary>
    /// Version 2 (sub-project 2 spec 3a): the Infrastructure system type and the Database server and Database templates.
    /// A database that already has version 1 gets only these.
    /// </summary>
    public static ReferenceDataVersion Version2 { get; } = new(
        2,
        [new(LookupCategories.SystemType, new LookupValue("Infrastructure", "Infrastructure", 30))],
        [],
        [],
        [SeededTemplates.DatabaseServer, SeededTemplates.Database]);

    /// <summary>Every version, oldest first. The last one's number is the version a fully seeded database records.</summary>
    public static IReadOnlyList<ReferenceDataVersion> Versions { get; } = [Version1, Version2];
}
