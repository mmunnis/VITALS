using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Records;

public class EffectiveLayoutTests
{
    [Fact]
    public void Includes_core_sections_and_fields_for_an_empty_template()
    {
        var layout = EffectiveLayout.Build(new TemplateDefinition(), new RecordDocument());
        Assert.Equal(new[] { "overview", "environments", "supportContacts" }, layout.Sections.Select(s => s.Section.Key));
        Assert.Equal("list", layout.Find("environments")!.Definition.Type);
    }

    [Fact]
    public void Orders_sections_and_fields()
    {
        var layout = EffectiveLayout.Build(SampleTemplates.Vended(), new RecordDocument());
        Assert.Equal(new[] { "overview", "environments", "supportContacts", "vendor", "certificatesAndSecrets" }, layout.Sections.Select(s => s.Section.Key));
        Assert.Equal(new[] { "serviceNowCi", "longDescription" }, layout.Sections[0].Fields.Select(f => f.Definition.Key));
    }

    [Fact]
    public void Record_only_sections_and_fields_are_marked()
    {
        var document = new RecordDocument
        {
            ExtraSections = [new SectionDefinition { Key = "operations", Title = "Operations", Order = 90 }],
            ExtraFields = [new FieldDefinition { Key = "maintenanceWindow", Section = "operations", Label = "Maintenance window", Type = "text" }],
        };
        var layout = EffectiveLayout.Build(SampleTemplates.Vended(), document);
        Assert.Equal(FieldSource.Record, layout.Sections[^1].Source);
        Assert.Equal(FieldSource.Record, layout.Find("maintenanceWindow")!.Source);
        Assert.Equal(FieldSource.Template, layout.Find("vendorName")!.Source);
    }

    [Fact]
    public void Record_only_field_that_collides_with_a_template_key_is_ignored()
    {
        var document = new RecordDocument
        {
            ExtraFields = [new FieldDefinition { Key = "vendorName", Section = "overview", Label = "Other", Type = "number" }],
        };
        Assert.Equal("text", EffectiveLayout.Build(SampleTemplates.Vended(), document).Find("vendorName")!.Definition.Type);
    }

    [Fact]
    public void Fields_in_missing_sections_fall_back_to_overview()
    {
        var document = new RecordDocument
        {
            ExtraFields = [new FieldDefinition { Key = "stray", Section = "gone", Label = "Stray", Type = "text" }],
        };
        var layout = EffectiveLayout.Build(new TemplateDefinition(), document);
        Assert.Contains(layout.Sections.Single(s => s.Section.Key == "overview").Fields, f => f.Definition.Key == "stray");
    }

    [Fact]
    public void Null_and_keyless_record_entries_are_skipped()
    {
        var document = RecordDocument.FromJson("""{"extraSections":[null,{"key":null,"title":"x"}],"extraFields":[null,{"key":null,"section":"overview","label":"x","type":"text"}]}""");
        var layout = EffectiveLayout.Build(new TemplateDefinition(), document);
        Assert.Equal(new[] { "overview", "environments", "supportContacts" }, layout.Sections.Select(s => s.Section.Key));
        Assert.DoesNotContain(layout.AllFields, f => f.Definition.Key is null);
    }

    [Fact]
    public void Duplicate_template_keys_keep_the_first_field()
    {
        var template = new TemplateDefinition
        {
            Fields =
            [
                new FieldDefinition { Key = "dup", Section = "overview", Label = "First", Type = "text" },
                new FieldDefinition { Key = "dup", Section = "overview", Label = "Second", Type = "number" },
                new FieldDefinition { Key = "environments", Section = "environments", Label = "Environments", Type = "list", Settings = new System.Text.Json.Nodes.JsonObject { ["itemType"] = "server" } },
                new FieldDefinition { Key = "environments", Section = "environments", Label = "Environments again", Type = "list", Settings = new System.Text.Json.Nodes.JsonObject { ["itemType"] = "server" } },
            ],
        };
        var layout = EffectiveLayout.Build(template, new RecordDocument());
        Assert.Equal("First", layout.Find("dup")!.Definition.Label);
        Assert.Single(layout.AllFields, f => f.Definition.Key == "environments");
    }
}
