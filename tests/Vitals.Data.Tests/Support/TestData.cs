using Vitals.Data.Entities;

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
