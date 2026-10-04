using Vitals.Data.Entities;
using Vitals.Data.Lookups;

namespace Vitals.Data.Tests.Support;

/// <summary>Small builders so tests read like the data they check.</summary>
internal static class TestData
{
    public static readonly DateTime Now = new(2026, 10, 3, 14, 30, 0, DateTimeKind.Utc);

    public static TemplateEntity Template(string name = "Vended System", TemplateAppliesTo appliesTo = TemplateAppliesTo.System) => new()
    {
        Name = name,
        AppliesTo = appliesTo,
        CurrentVersion = 1,
        CreatedAt = Now,
        CreatedBy = "Test",
        UpdatedAt = Now,
        UpdatedBy = "Test",
    };

    public static TemplateVersionEntity Version(TemplateEntity template, int version = 1, string definition = "{}") => new()
    {
        TemplateId = template.Id,
        Version = version,
        Definition = definition,
        CreatedAt = Now,
        CreatedBy = "Test",
    };

    public static SystemRecord System(TemplateEntity template, string name = "Harbor HR") => new()
    {
        Name = name,
        TemplateId = template.Id,
        TemplateVersion = template.CurrentVersion,
        TypeCode = "Vended",
        ClassCode = "A",
        NextReviewDue = new DateOnly(2027, 1, 1),
        CreatedAt = Now,
        CreatedBy = "Test",
        UpdatedAt = Now,
        UpdatedBy = "Test",
    };

    public static ComponentRecord Component(SystemRecord system, string name = "Payroll export feed") => new()
    {
        Name = name,
        SystemId = system.Id,
        TemplateId = system.TemplateId,
        TemplateVersion = system.TemplateVersion,
        NextReviewDue = new DateOnly(2027, 1, 1),
        CreatedAt = Now,
        CreatedBy = "Test",
        UpdatedAt = Now,
        UpdatedBy = "Test",
    };

    /// <summary>The reference data spec section 4.5 seeds (seeding itself arrives in Phase 5).</summary>
    public static async Task AddDefaultLookupsAsync(VitalsDbContext db)
    {
        db.LookupValues.AddRange(
            Lookup(LookupCategories.SystemType, "Vended", 10),
            Lookup(LookupCategories.SystemType, "Developed", 20),
            Lookup(LookupCategories.SystemClass, "A", 10, 90),
            Lookup(LookupCategories.SystemClass, "B", 20, 180),
            Lookup(LookupCategories.SystemClass, "C", 30, 365),
            Lookup(LookupCategories.SystemClass, "D", 40, 365),
            Lookup(LookupCategories.Environment, "Development", 10),
            Lookup(LookupCategories.Environment, "Integration", 20),
            Lookup(LookupCategories.Environment, "Production", 30),
            Lookup(LookupCategories.LinkType, "depends-on", 10, label: "Depends on", inverseLabel: "Required by"),
            Lookup(LookupCategories.LinkType, "integrates-with", 20, label: "Integrates with", inverseLabel: "Integrates with"),
            Lookup(LookupCategories.LinkType, "replaced-by", 30, label: "Replaced by", inverseLabel: "Replaces"));
        await db.SaveChangesAsync();
    }

    public static LookupValueEntity Lookup(string category, string code, int sortOrder, int? reviewCycleDays = null, string? label = null, string? inverseLabel = null) => new()
    {
        Category = category,
        Code = code,
        Label = label ?? code,
        SortOrder = sortOrder,
        ReviewCycleDays = reviewCycleDays,
        InverseLabel = inverseLabel,
    };

    /// <summary>Adds a template (version 1) and a system that uses it, and saves.</summary>
    public static async Task<SystemRecord> AddSystemAsync(VitalsDbContext db, string name = "Harbor HR")
    {
        var template = Template();
        var system = System(template, name);
        db.AddRange(template, Version(template), system);
        await db.SaveChangesAsync();
        return system;
    }
}
