using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Templates;

namespace Vitals.Core.Tests.Support;

internal static class SampleTemplates
{
    /// <summary>A trimmed "Vended System" template shaped like the seeded one.</summary>
    public static TemplateDefinition Vended() => new()
    {
        Sections =
        [
            new SectionDefinition { Key = "vendor", Title = "Vendor", Order = 40 },
            new SectionDefinition { Key = "certificatesAndSecrets", Title = "Certificates and secrets", Order = 50 },
        ],
        Fields =
        [
            new FieldDefinition { Key = "serviceNowCi", Section = "overview", Label = "ServiceNow CI", Type = "externalReference", Settings = new JsonObject { ["source"] = "ServiceNow CI" }, Order = 5, Pinned = true },
            new FieldDefinition { Key = "vendorName", Section = "vendor", Label = "Vendor name", Type = "text", Required = true, Order = 10 },
            new FieldDefinition { Key = "renewalDate", Section = "vendor", Label = "Renewal date", Type = "date", Settings = new JsonObject { ["watch"] = true }, Order = 20 },
            new FieldDefinition { Key = "certificates", Section = "certificatesAndSecrets", Label = "Certificates", Type = "list", Settings = new JsonObject { ["itemType"] = "certificate" }, Order = 10 },
            new FieldDefinition { Key = "secrets", Section = "certificatesAndSecrets", Label = "Secrets", Type = "list", Settings = new JsonObject { ["itemType"] = "secret" }, Order = 20 },
        ],
    };

    public static FieldDefinition Field(string key, string type, string section = "vendor", string? settingsJson = null) => new()
    {
        Key = key,
        Section = section,
        Label = key,
        Type = type,
        Settings = settingsJson is null ? null : F.Obj(settingsJson),
    };

    public static TemplateDefinition WithVendorSection(params FieldDefinition[] fields) => new()
    {
        Sections = [new SectionDefinition { Key = "vendor", Title = "Vendor", Order = 40 }],
        Fields = fields,
    };
}
