using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Core;
using Vitals.Core.Templates;
using Vitals.Data.Entities;
using Vitals.Data.Lookups;
using Vitals.Data.Templates;

namespace Vitals.Api.Tests.Support;

/// <summary>The ids of the two templates <see cref="ReferenceData"/> adds to a factory's database.</summary>
public sealed record SeededTemplates(Guid System, Guid Component);

/// <summary>
/// The lookups of spec 4.5 and two templates, added through the services once per factory (seeding arrives in Phase 5).
/// Tests that share a factory share this data, so they never change it: a test that changes lookups, settings or
/// templates uses a factory of its own (<c>factory.With()</c>) or a template it created.
/// </summary>
public static class ReferenceData
{
    /// <summary>A pinned external reference in Overview, and a required text and a watched date in Vendor.</summary>
    public const string SystemDefinition = """
        {
          "sections": [ { "key": "vendor", "title": "Vendor", "order": 40 } ],
          "fields": [
            { "key": "serviceNowCi", "section": "overview", "label": "ServiceNow CI", "type": "externalReference", "settings": { "source": "ServiceNow CI" }, "order": 5, "pinned": true },
            { "key": "vendorName", "section": "vendor", "label": "Vendor name", "type": "text", "required": true, "order": 10 },
            { "key": "renewalDate", "section": "vendor", "label": "Renewal date", "type": "date", "settings": { "watch": true }, "order": 20 }
          ]
        }
        """;

    /// <summary>A schedule in Job.</summary>
    public const string ComponentDefinition = """
        {
          "sections": [ { "key": "job", "title": "Job", "order": 40 } ],
          "fields": [ { "key": "schedule", "section": "job", "label": "Schedule", "type": "text", "order": 10 } ]
        }
        """;

    private static readonly ConditionalWeakTable<object, Lazy<Task<SeededTemplates>>> Seeded = new();

    /// <summary>Adds the reference data to the factory's database the first time it is asked for, and returns the template ids.</summary>
    public static Task<SeededTemplates> ReferenceDataAsync(this WebApplicationFactory<Program> factory) =>
        Seeded.GetValue(factory, _ => new Lazy<Task<SeededTemplates>>(() => SeedAsync(factory))).Value;

    public static TemplateDefinition Definition(string json) => JsonSerializer.Deserialize<TemplateDefinition>(json, VitalsJson.Options)!;

    private static async Task<SeededTemplates> SeedAsync(WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        var lookups = scope.ServiceProvider.GetRequiredService<LookupService>();
        await ReplaceAsync(lookups, LookupCategories.SystemType, new("Vended", "Vended", 10), new("Developed", "Developed", 20));
        await ReplaceAsync(
            lookups,
            LookupCategories.SystemClass,
            new("A", "A", 10, ReviewCycleDays: 90),
            new("B", "B", 20, ReviewCycleDays: 180),
            new("C", "C", 30, ReviewCycleDays: 365),
            new("D", "D", 40, ReviewCycleDays: 365));
        await ReplaceAsync(lookups, LookupCategories.Environment, new("Development", "Development", 10), new("Production", "Production", 20));
        await ReplaceAsync(
            lookups,
            LookupCategories.LinkType,
            new("depends-on", "Depends on", 10, InverseLabel: "Required by"),
            new("replaced-by", "Replaced by", 20, InverseLabel: "Replaces"));

        var templates = scope.ServiceProvider.GetRequiredService<TemplateService>();
        return new SeededTemplates(
            await CreateTemplateAsync(templates, "Vended System", TemplateAppliesTo.System, SystemDefinition),
            await CreateTemplateAsync(templates, "Interface", TemplateAppliesTo.Component, ComponentDefinition));
    }

    private static async Task ReplaceAsync(LookupService lookups, string category, params LookupValue[] values)
    {
        var result = await lookups.ReplaceCategoryAsync(category, values, expectedVersion: 0);
        Assert.True(result.IsOk, $"{category}: {result.Message}");
    }

    private static async Task<Guid> CreateTemplateAsync(TemplateService templates, string name, TemplateAppliesTo appliesTo, string definition)
    {
        var result = await templates.CreateAsync(new NewTemplate(name, appliesTo, null, Definition(definition)));
        Assert.True(result.IsOk, $"{name}: {result.Message} {string.Join("; ", result.Errors.Select(e => $"{e.Path}: {e.Message}"))}");
        return result.Value!.Id;
    }
}
