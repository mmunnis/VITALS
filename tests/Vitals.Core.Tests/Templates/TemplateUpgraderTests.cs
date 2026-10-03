using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Core.Tests.Support;
using static Vitals.Core.Tests.Support.SampleTemplates;

namespace Vitals.Core.Tests.Templates;

public class TemplateUpgraderTests
{
    private static RecordDocument Doc(string valuesJson, params FieldDefinition[] extra) => new()
    {
        Values = F.Obj(valuesJson),
        ExtraFields = [.. extra],
    };

    [Fact]
    public void Removed_field_with_a_value_becomes_record_only_and_keeps_its_section()
    {
        var result = TemplateUpgrader.Upgrade(Doc("""{"escalation":"Tier 2 through the portal"}"""), WithVendorSection(Field("escalation", "text")), new TemplateDefinition());
        Assert.Equal("escalation", Assert.Single(result.Document.ExtraFields).Key);
        Assert.Equal("vendor", Assert.Single(result.Document.ExtraSections).Key);
        Assert.Equal("Tier 2 through the portal", result.Document.Values["escalation"]!.GetValue<string>());
    }

    [Fact]
    public void Removed_field_without_a_value_is_dropped()
    {
        var result = TemplateUpgrader.Upgrade(Doc("{}"), WithVendorSection(Field("escalation", "text")), new TemplateDefinition());
        Assert.Empty(result.Document.ExtraFields);
        Assert.Empty(result.Document.ExtraSections);
    }

    [Fact]
    public void Record_only_field_is_adopted_when_the_template_adds_the_same_key_and_type()
    {
        var extra = Field("maintenanceWindow", "text", section: "overview");
        var result = TemplateUpgrader.Upgrade(Doc("""{"maintenanceWindow":"Sundays"}""", extra), new TemplateDefinition(), WithVendorSection(Field("maintenanceWindow", "text")));
        Assert.Empty(result.Document.ExtraFields);
        Assert.Equal("Sundays", result.Document.Values["maintenanceWindow"]!.GetValue<string>());
        Assert.Empty(result.RenamedKeys);
    }

    [Fact]
    public void Record_only_field_with_a_conflicting_type_is_renamed()
    {
        var extra = Field("maintenanceWindow", "text", section: "overview");
        var result = TemplateUpgrader.Upgrade(Doc("""{"maintenanceWindow":"Sundays"}""", extra), new TemplateDefinition(), WithVendorSection(Field("maintenanceWindow", "date")));
        Assert.Equal("maintenanceWindowRecord", result.RenamedKeys["maintenanceWindow"]);
        Assert.False(result.Document.Values.ContainsKey("maintenanceWindow"));
        Assert.Equal("Sundays", result.Document.Values["maintenanceWindowRecord"]!.GetValue<string>());
        var renamed = Assert.Single(result.Document.ExtraFields);
        Assert.Equal(("maintenanceWindowRecord", "text"), (renamed.Key, renamed.Type));
    }

    [Fact]
    public void Template_field_whose_type_changed_is_renamed_defensively()
    {
        var result = TemplateUpgrader.Upgrade(Doc("""{"foo":"abc"}"""), WithVendorSection(Field("foo", "text")), WithVendorSection(Field("foo", "number")));
        Assert.Equal("fooRecord", result.RenamedKeys["foo"]);
        Assert.Equal("abc", result.Document.Values["fooRecord"]!.GetValue<string>());
    }

    [Fact]
    public void Upgrade_does_not_modify_the_original_document()
    {
        var original = Doc("""{"escalation":"x"}""");
        TemplateUpgrader.Upgrade(original, WithVendorSection(Field("escalation", "text")), new TemplateDefinition());
        Assert.Empty(original.ExtraFields);
    }

    [Fact]
    public void Null_entries_in_the_document_and_templates_are_skipped_not_thrown_on()
    {
        var document = new RecordDocument
        {
            Values = F.Obj("""{"escalation":"x"}"""),
            ExtraFields = [null!],
            ExtraSections = [null!],
        };
        var from = WithVendorSection(Field("escalation", "text"), null!);
        var to = new TemplateDefinition { Sections = [null!], Fields = [null!] };

        var result = TemplateUpgrader.Upgrade(document, from, to);

        Assert.Contains(result.Document.ExtraFields, f => f?.Key == "escalation");
        Assert.Contains(result.Document.ExtraSections, s => s?.Key == "vendor");
        Assert.Empty(result.RenamedKeys);
    }

    [Fact]
    public void A_stored_key_that_is_not_a_valid_key_is_left_as_is_instead_of_renamed()
    {
        var extra = Field("Bad Key", "text", section: "overview");
        var result = TemplateUpgrader.Upgrade(Doc("""{"Bad Key":"x"}""", extra), new TemplateDefinition(), WithVendorSection(Field("Bad Key", "date")));
        Assert.Empty(result.RenamedKeys);
        Assert.Equal("Bad Key", Assert.Single(result.Document.ExtraFields).Key);
        Assert.Equal("x", result.Document.Values["Bad Key"]!.GetValue<string>());
    }
}
