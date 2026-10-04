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

    private static void AssertValid(UpgradeResult upgraded, TemplateDefinition to, RecordDocument original)
    {
        var processed = new DocumentProcessor(F.Registry).Process(upgraded.Document, to, FakeContext.Default, previous: original);
        Assert.True(processed.IsValid, string.Join("; ", processed.Errors.Select(e => $"{e.Path}: {e.Message}")));
    }

    private static TemplateDefinition Table(string key, params string[] columns) => WithVendorSection(
        Field(key, "table", settingsJson: "{\"columns\":[" + string.Join(",", columns.Select(c => $"{{\"key\":\"{c}\",\"label\":\"{c}\",\"type\":\"text\"}}")) + "]}"));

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

    [Fact]
    public void Record_only_field_in_a_section_the_new_version_removes_keeps_a_valid_section()
    {
        var original = Doc("""{"maintenanceWindow":"Sundays"}""", Field("maintenanceWindow", "text", section: "vendor"));
        var to = new TemplateDefinition();
        var result = TemplateUpgrader.Upgrade(original, WithVendorSection(), to);
        Assert.Equal("vendor", Assert.Single(result.Document.ExtraSections).Key);
        AssertValid(result, to, original);
    }

    [Fact]
    public void Extra_section_that_the_new_version_adds_as_a_template_section_is_removed()
    {
        var original = Doc("""{"maintenanceWindow":"Sundays"}""", Field("maintenanceWindow", "text", section: "vendor"));
        original.ExtraSections.Add(new SectionDefinition { Key = "vendor", Title = "Vendor", Order = 40 });
        var to = WithVendorSection();
        var result = TemplateUpgrader.Upgrade(original, new TemplateDefinition(), to);
        Assert.Empty(result.Document.ExtraSections);
        Assert.Equal("Sundays", result.Document.Values["maintenanceWindow"]!.GetValue<string>());
        AssertValid(result, to, original);
    }

    [Fact]
    public void Upgrading_twice_does_not_duplicate_removed_fields()
    {
        var original = Doc("""{"escalation":"Tier 2"}""");
        var from = WithVendorSection(Field("escalation", "text"));
        var to = new TemplateDefinition();
        var once = TemplateUpgrader.Upgrade(original, from, to);
        var twice = TemplateUpgrader.Upgrade(once.Document, from, to);
        Assert.Single(twice.Document.ExtraFields);
        Assert.Equal(once.Document.ToJson(), twice.Document.ToJson());
        AssertValid(twice, to, once.Document);
    }

    [Fact]
    public void List_item_type_change_renames_and_keeps_item_ids()
    {
        var id = Guid.NewGuid();
        var original = Doc($$"""{"secrets":[{"id":"{{id}}","name":"API key"}]}""");
        var from = WithVendorSection(Field("secrets", "list", settingsJson: """{"itemType":"secret"}"""));
        var to = WithVendorSection(Field("secrets", "list", settingsJson: """{"itemType":"contact"}"""));
        var result = TemplateUpgrader.Upgrade(original, from, to);
        Assert.Equal("secretsRecord", result.RenamedKeys["secrets"]);
        Assert.Equal(id.ToString(), result.Document.Values["secretsRecord"]![0]!["id"]!.GetValue<string>());
        Assert.False(result.Document.Values.ContainsKey("secrets"));
        AssertValid(result, to, original);
    }

    [Fact]
    public void Table_column_removed_is_renamed()
    {
        var original = Doc($$"""{"ports":[{"id":"{{Guid.NewGuid()}}","a":"1","b":"2"}]}""");
        var to = Table("ports", "a");
        var result = TemplateUpgrader.Upgrade(original, Table("ports", "a", "b"), to);
        Assert.Equal("portsRecord", result.RenamedKeys["ports"]);
        Assert.Equal("2", result.Document.Values["portsRecord"]![0]!["b"]!.GetValue<string>());
        AssertValid(result, to, original);
    }

    [Fact]
    public void Table_column_added_is_adopted_without_renaming()
    {
        var original = Doc($$"""{"ports":[{"id":"{{Guid.NewGuid()}}","a":"1"}]}""");
        var to = Table("ports", "a", "b");
        var result = TemplateUpgrader.Upgrade(original, Table("ports", "a"), to);
        Assert.Empty(result.RenamedKeys);
        Assert.Empty(result.Document.ExtraFields);
        Assert.Equal("1", result.Document.Values["ports"]![0]!["a"]!.GetValue<string>());
        AssertValid(result, to, original);
    }

    [Fact]
    public void Removed_field_whose_section_still_exists_adds_no_extra_section()
    {
        var original = Doc("""{"escalation":"Tier 2"}""");
        var to = WithVendorSection(Field("other", "text"));
        var result = TemplateUpgrader.Upgrade(original, WithVendorSection(Field("escalation", "text")), to);
        Assert.Equal("escalation", Assert.Single(result.Document.ExtraFields).Key);
        Assert.Empty(result.Document.ExtraSections);
        AssertValid(result, to, original);
    }

    [Fact]
    public void Rename_picks_the_next_free_key_when_the_new_template_already_uses_the_first()
    {
        var original = Doc("""{"foo":"abc"}""");
        var to = WithVendorSection(Field("foo", "number"), Field("fooRecord", "text"));
        var result = TemplateUpgrader.Upgrade(original, WithVendorSection(Field("foo", "text")), to);
        Assert.Equal("fooRecord2", result.RenamedKeys["foo"]);
        Assert.Equal("abc", result.Document.Values["fooRecord2"]!.GetValue<string>());
        AssertValid(result, to, original);
    }

    [Fact]
    public void Upgrading_to_the_same_version_changes_nothing()
    {
        var original = Doc("""{"vendorName":"Acme","note":"hello"}""", Field("note", "text", section: "overview"));
        var result = TemplateUpgrader.Upgrade(original, Vended(), Vended());
        Assert.Equal(original.ToJson(), result.Document.ToJson());
        Assert.Empty(result.RenamedKeys);
        AssertValid(result, Vended(), original);
    }
}
