using System.Text.Json;
using Vitals.Core.Fields;
using Vitals.Core.Templates;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Templates;

public class TemplateDefinitionValidatorTests
{
    private readonly TemplateDefinitionValidator _validator = new(F.Registry);

    [Fact]
    public void Sample_template_is_valid()
    {
        Assert.Empty(_validator.Validate(SampleTemplates.Vended()));
    }

    [Fact]
    public void Unknown_types_bad_keys_and_missing_sections_are_reported()
    {
        var template = SampleTemplates.WithVendorSection(
            SampleTemplates.Field("hologram", "hologram"),
            SampleTemplates.Field("Bad_Key", "text"),
            SampleTemplates.Field("orphan", "text", section: "nowhere"));
        var paths = _validator.Validate(template).Select(e => e.Path).ToList();
        Assert.Contains("fields[0].type", paths);
        Assert.Contains("fields[1].key", paths);
        Assert.Contains("fields[2].section", paths);
    }

    [Fact]
    public void Duplicate_field_keys_are_reported()
    {
        var template = SampleTemplates.WithVendorSection(SampleTemplates.Field("a", "text"), SampleTemplates.Field("a", "text"));
        Assert.Equal("fields[1].key", Assert.Single(_validator.Validate(template)).Path);
    }

    [Fact]
    public void Field_settings_are_validated()
    {
        var template = SampleTemplates.WithVendorSection(SampleTemplates.Field("servers", "list", settingsJson: """{"itemType":"table"}"""));
        Assert.Equal("fields[0].settings.itemType", Assert.Single(_validator.Validate(template)).Path);
    }

    [Fact]
    public void Core_field_types_cannot_change()
    {
        var template = new TemplateDefinition { Fields = [SampleTemplates.Field("supportContacts", "text", section: "supportContacts")] };
        Assert.Equal("fields[0].type", Assert.Single(_validator.Validate(template)).Path);
    }

    [Fact]
    public void A_key_cannot_change_type_against_any_earlier_version()
    {
        var v1 = SampleTemplates.WithVendorSection(SampleTemplates.Field("foo", "text"));
        var v2 = SampleTemplates.WithVendorSection();
        var v3 = SampleTemplates.WithVendorSection(SampleTemplates.Field("foo", "number"));
        var error = Assert.Single(_validator.Validate(v3, [v1, v2]));
        Assert.Equal("fields[0].type", error.Path);
        Assert.Equal(TemplateDefinitionValidator.TypeChangeMessage, error.Message);
    }

    [Fact]
    public void List_item_type_changes_are_type_changes()
    {
        var v1 = SampleTemplates.WithVendorSection(SampleTemplates.Field("people", "list", settingsJson: """{"itemType":"contact"}"""));
        var v2 = SampleTemplates.WithVendorSection(SampleTemplates.Field("people", "list", settingsJson: """{"itemType":"text"}"""));
        Assert.Single(_validator.Validate(v2, [v1]));
    }

    [Fact]
    public void Tables_may_add_columns_but_not_retype_them()
    {
        const string v1Columns = """{"columns":[{"key":"port","label":"Port","type":"number"}]}""";
        const string added = """{"columns":[{"key":"port","label":"Port","type":"number"},{"key":"protocol","label":"Protocol","type":"text"}]}""";
        const string retyped = """{"columns":[{"key":"port","label":"Port","type":"text"}]}""";
        var v1 = SampleTemplates.WithVendorSection(SampleTemplates.Field("ports", "table", settingsJson: v1Columns));
        Assert.Empty(_validator.Validate(SampleTemplates.WithVendorSection(SampleTemplates.Field("ports", "table", settingsJson: added)), [v1]));
        Assert.Single(_validator.Validate(SampleTemplates.WithVendorSection(SampleTemplates.Field("ports", "table", settingsJson: retyped)), [v1]));
    }

    [Fact]
    public void Tables_may_not_remove_columns()
    {
        const string v1Columns = """{"columns":[{"key":"port","label":"Port","type":"number"},{"key":"protocol","label":"Protocol","type":"text"}]}""";
        const string removed = """{"columns":[{"key":"port","label":"Port","type":"number"}]}""";
        var v1 = SampleTemplates.WithVendorSection(SampleTemplates.Field("ports", "table", settingsJson: v1Columns));
        var error = Assert.Single(_validator.Validate(SampleTemplates.WithVendorSection(SampleTemplates.Field("ports", "table", settingsJson: removed)), [v1]));
        Assert.Equal("fields[0].type", error.Path);
        Assert.Equal(TemplateDefinitionValidator.TypeChangeMessage, error.Message);
    }

    [Fact]
    public void Null_sections_fields_and_entries_are_reported_not_thrown()
    {
        Assert.Empty(_validator.Validate(new TemplateDefinition { Sections = null!, Fields = null! }));

        var template = new TemplateDefinition { Sections = [null!], Fields = [null!] };
        var errors = _validator.Validate(template);
        Assert.Contains(errors, e => e.Path == "sections[0]" && e.Message == "Expected a section.");
        Assert.Contains(errors, e => e.Path == "fields[0]" && e.Message == "Expected a field.");
    }

    [Fact]
    public void Earlier_versions_with_nulls_do_not_throw()
    {
        var earlier = new TemplateDefinition { Sections = [null!], Fields = [null!] };
        Assert.Empty(_validator.Validate(SampleTemplates.WithVendorSection(SampleTemplates.Field("a", "text")), [earlier, new TemplateDefinition { Sections = null!, Fields = null! }]));
    }

    [Fact]
    public void A_null_or_blank_type_is_reported_not_thrown()
    {
        var template = JsonSerializer.Deserialize<TemplateDefinition>(
            """{"sections":[{"key":"vendor","title":"Vendor"}],"fields":[{"key":"a","section":"vendor","label":"A","type":null},{"key":"b","section":"vendor","label":"B","type":" "}]}""",
            VitalsJson.Options)!;
        var errors = _validator.Validate(template);
        Assert.Equal(new[] { "fields[0].type", "fields[1].type" }, errors.Select(e => e.Path));
        Assert.All(errors, e => Assert.Equal("Choose a field type.", e.Message));
    }

    [Fact]
    public void Core_fields_must_stay_in_their_section()
    {
        var template = new TemplateDefinition
        {
            Sections = [new SectionDefinition { Key = "vendor", Title = "Vendor" }],
            Fields = [SampleTemplates.Field("environments", "list", section: "vendor", settingsJson: """{"itemType":"server"}""")],
        };
        var error = Assert.Single(_validator.Validate(template));
        Assert.Equal("fields[0].section", error.Path);
        Assert.Equal("Core fields stay in their section.", error.Message);
    }

    [Fact]
    public void Core_fields_can_be_relabelled_without_restating_settings()
    {
        var template = new TemplateDefinition { Fields = [SampleTemplates.Field("environments", "list", section: "environments")] };
        Assert.Empty(_validator.Validate(template));
    }

    [Fact]
    public void Core_fields_cannot_change_item_type_even_when_restated()
    {
        var template = new TemplateDefinition
        {
            Fields = [SampleTemplates.Field("environments", "list", section: "environments", settingsJson: """{"itemType":"text"}""")],
        };
        var error = Assert.Single(_validator.Validate(template));
        Assert.Equal("fields[0].type", error.Path);
        Assert.Equal("The type of a core field cannot change.", error.Message);
    }

    [Fact]
    public void Server_columns_chosen_for_the_core_environments_are_checked()
    {
        var template = new TemplateDefinition
        {
            Fields = [SampleTemplates.Field("environments", "list", section: "environments", settingsJson: """{"itemType":"server","itemSettings":{"columns":["host","racks"]}}""")],
        };

        var error = Assert.Single(_validator.Validate(template));

        Assert.Equal("fields[0].settings.itemSettings.columns[1]", error.Path);
    }
}
