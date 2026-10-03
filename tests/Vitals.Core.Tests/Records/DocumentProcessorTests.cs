using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Records;

public class DocumentProcessorTests
{
    private readonly DocumentProcessor _processor = new(F.Registry);

    private static RecordDocument Doc(string valuesJson, List<FieldDefinition>? extraFields = null) => new()
    {
        Values = F.Obj(valuesJson),
        ExtraFields = extraFields ?? [],
    };

    [Fact]
    public void Valid_values_are_normalized()
    {
        var result = _processor.Process(Doc("""{"vendorName":"  Northwind Cloud Systems  ","renewalDate":"2027-06-30"}"""), SampleTemplates.Vended(), FakeContext.Default);
        Assert.True(result.IsValid);
        Assert.Equal("Northwind Cloud Systems", result.Document.Values["vendorName"]!.GetValue<string>());
    }

    [Theory]
    [InlineData(99)]
    [InlineData(0)]
    [InlineData(-3)]
    public void Output_always_carries_the_current_schema_version(int incomingVersion)
    {
        var incoming = RecordDocument.FromJson($$$"""{"schemaVersion":{{{incomingVersion}}},"values":{}}""");
        Assert.Equal(incomingVersion, incoming.SchemaVersion);

        var result = _processor.Process(incoming, SampleTemplates.Vended(), FakeContext.Default);

        Assert.Equal(1, result.Document.SchemaVersion);
        Assert.Equal(RecordDocument.CurrentSchemaVersion, result.Document.SchemaVersion);
    }

    [Fact]
    public void Unknown_value_keys_are_errors()
    {
        var result = _processor.Process(Doc("""{"bogus":"x"}"""), SampleTemplates.Vended(), FakeContext.Default);
        Assert.Equal("values.bogus", Assert.Single(result.Errors).Path);
    }

    [Fact]
    public void Malformed_ip_is_reported_at_its_item_path()
    {
        var id = Guid.NewGuid();
        var document = Doc($$"""{"environments":[{"id":"{{id}}","host":"hrapp-p01.corp.riverton.gov","ips":["10.20.4.311"],"environment":"Production"}]}""");
        var error = Assert.Single(_processor.Process(document, SampleTemplates.Vended(), FakeContext.Default).Errors);
        Assert.Equal($"values.environments[{id}].ips[0]", error.Path);
        Assert.Equal("10.20.4.311 is not a valid IPv4 address.", error.Message);
    }

    [Fact]
    public void Empty_required_fields_do_not_block_saving()
    {
        var result = _processor.Process(Doc("{}"), SampleTemplates.Vended(), FakeContext.Default);
        Assert.True(result.IsValid);
        Assert.Contains("vendorName", result.MissingRequired);
    }

    [Fact]
    public void Blank_values_are_dropped()
    {
        var result = _processor.Process(Doc("""{"vendorName":"   "}"""), SampleTemplates.Vended(), FakeContext.Default);
        Assert.False(result.Document.Values.ContainsKey("vendorName"));
    }

    [Fact]
    public void Record_only_fields_are_validated_and_kept()
    {
        List<FieldDefinition> extra = [new() { Key = "maintenanceWindow", Section = "overview", Label = "Maintenance window", Type = "text" }];
        var result = _processor.Process(Doc("""{"maintenanceWindow":"Sundays 02:00–04:00 Central"}""", extra), SampleTemplates.Vended(), FakeContext.Default);
        Assert.True(result.IsValid);
        Assert.Equal("maintenanceWindow", Assert.Single(result.Document.ExtraFields).Key);
    }

    [Fact]
    public void Record_only_field_cannot_reuse_a_template_key()
    {
        List<FieldDefinition> extra = [new() { Key = "vendorName", Section = "overview", Label = "Vendor", Type = "text" }];
        var result = _processor.Process(Doc("{}", extra), SampleTemplates.Vended(), FakeContext.Default);
        Assert.Equal("extraFields[0].key", Assert.Single(result.Errors).Path);
    }

    [Fact]
    public void Record_only_field_needs_an_existing_section()
    {
        List<FieldDefinition> extra = [new() { Key = "note", Section = "nowhere", Label = "Note", Type = "text" }];
        Assert.Equal("extraFields[0].section", Assert.Single(_processor.Process(Doc("{}", extra), SampleTemplates.Vended(), FakeContext.Default).Errors).Path);
    }

    [Fact]
    public void New_record_only_field_with_unknown_type_is_rejected()
    {
        List<FieldDefinition> extra = [new() { Key = "legacy", Section = "overview", Label = "Legacy", Type = "hologram" }];
        Assert.Equal("extraFields[0].type", Assert.Single(_processor.Process(Doc("{}", extra), SampleTemplates.Vended(), FakeContext.Default).Errors).Path);
    }

    [Fact]
    public void Existing_unknown_type_values_pass_through()
    {
        List<FieldDefinition> extra = [new() { Key = "legacy", Section = "overview", Label = "Legacy", Type = "hologram" }];
        var previous = Doc("""{"legacy":{"beam":1}}""", extra);
        var result = _processor.Process(Doc("""{"legacy":{"beam":1}}""", extra), SampleTemplates.Vended(), FakeContext.Default, previous);
        Assert.True(result.IsValid);
        Assert.Equal(1, result.Document.Values["legacy"]!["beam"]!.GetValue<int>());
    }

    [Fact]
    public void Record_only_section_cannot_reuse_a_template_section_key()
    {
        var document = new RecordDocument { ExtraSections = [new SectionDefinition { Key = "vendor", Title = "Mine" }] };
        Assert.Equal("extraSections[0].key", Assert.Single(_processor.Process(document, SampleTemplates.Vended(), FakeContext.Default).Errors).Path);
    }

    [Fact]
    public void Input_document_is_not_modified()
    {
        var input = Doc("""{"vendorName":"  spaced  "}""");
        _processor.Process(input, SampleTemplates.Vended(), FakeContext.Default);
        Assert.Equal("  spaced  ", input.Values["vendorName"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("""{"values":null}""")]
    [InlineData("""{"extraFields":null}""")]
    [InlineData("""{"extraSections":null}""")]
    public void Null_collections_are_valid_and_empty(string json)
    {
        var result = _processor.Process(RecordDocument.FromJson(json), SampleTemplates.Vended(), FakeContext.Default);
        Assert.True(result.IsValid);
    }

    [Fact]
    public void Null_extra_field_entry_is_an_error_and_skipped()
    {
        var result = _processor.Process(RecordDocument.FromJson("""{"extraFields":[null]}"""), SampleTemplates.Vended(), FakeContext.Default);
        var error = Assert.Single(result.Errors);
        Assert.Equal("extraFields[0]", error.Path);
        Assert.Equal("Expected a field.", error.Message);
    }

    [Fact]
    public void Null_extra_section_entry_is_an_error_and_skipped()
    {
        var result = _processor.Process(RecordDocument.FromJson("""{"extraSections":[null]}"""), SampleTemplates.Vended(), FakeContext.Default);
        var error = Assert.Single(result.Errors);
        Assert.Equal("extraSections[0]", error.Path);
        Assert.Equal("Expected a section.", error.Message);
    }

    [Fact]
    public void Extra_section_with_null_key_and_title_is_reported()
    {
        var result = _processor.Process(RecordDocument.FromJson("""{"extraSections":[{"key":null,"title":null}]}"""), SampleTemplates.Vended(), FakeContext.Default);
        Assert.Equal(new[] { "extraSections[0].key", "extraSections[0].title" }, result.Errors.Select(e => e.Path));
    }

    [Fact]
    public void Extra_field_with_null_members_is_reported_without_throwing()
    {
        var result = _processor.Process(RecordDocument.FromJson("""{"extraFields":[{"key":null,"section":null,"label":null,"type":null}]}"""), SampleTemplates.Vended(), FakeContext.Default);
        Assert.Equal(
            new[] { "extraFields[0].key", "extraFields[0].label", "extraFields[0].section", "extraFields[0].type" },
            result.Errors.Select(e => e.Path).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Extra_field_with_a_null_label_or_type_is_reported()
    {
        var result = _processor.Process(
            RecordDocument.FromJson("""{"extraFields":[{"key":"a","section":"overview","label":null,"type":"text"},{"key":"b","section":"overview","label":"B","type":null}]}"""),
            SampleTemplates.Vended(),
            FakeContext.Default);
        Assert.Equal(new[] { "extraFields[0].label", "extraFields[1].type" }, result.Errors.Select(e => e.Path));
    }

    [Fact]
    public void Previous_document_with_null_entries_and_keys_is_tolerated()
    {
        var previous = RecordDocument.FromJson("""{"extraFields":[null,{"key":null,"section":"overview","label":"x","type":"text"}]}""");
        List<FieldDefinition> extra = [new() { Key = "note", Section = "overview", Label = "Note", Type = "text" }];
        var result = _processor.Process(Doc("""{"note":"hi"}""", extra), SampleTemplates.Vended(), FakeContext.Default, previous);
        Assert.True(result.IsValid);
    }

    [Fact]
    public void Record_only_field_cannot_change_type()
    {
        List<FieldDefinition> before = [new() { Key = "note", Section = "overview", Label = "Note", Type = "text" }];
        List<FieldDefinition> after = [new() { Key = "note", Section = "overview", Label = "Note", Type = "number" }];
        var result = _processor.Process(Doc("{}", after), SampleTemplates.Vended(), FakeContext.Default, Doc("{}", before));
        var error = Assert.Single(result.Errors);
        Assert.Equal("extraFields[0].type", error.Path);
        Assert.Equal("Add a new field instead of changing the type of an existing one.", error.Message);
    }

    [Fact]
    public void Unknown_type_values_are_read_only_and_keep_the_previous_value()
    {
        List<FieldDefinition> extra = [new() { Key = "legacy", Section = "overview", Label = "Legacy", Type = "hologram" }];
        var previous = Doc("""{"legacy":{"beam":1}}""", extra);
        var result = _processor.Process(Doc("""{"legacy":{"beam":2}}""", extra), SampleTemplates.Vended(), FakeContext.Default, previous);
        Assert.True(result.IsValid);
        Assert.Equal(1, result.Document.Values["legacy"]!["beam"]!.GetValue<int>());
    }

    [Fact]
    public void Unknown_type_values_without_a_previous_value_are_dropped()
    {
        List<FieldDefinition> extra = [new() { Key = "legacy", Section = "overview", Label = "Legacy", Type = "hologram" }];
        var previous = Doc("{}", extra);
        var result = _processor.Process(Doc("""{"legacy":{"beam":2}}""", extra), SampleTemplates.Vended(), FakeContext.Default, previous);
        Assert.True(result.IsValid);
        Assert.False(result.Document.Values.ContainsKey("legacy"));
    }

    [Fact]
    public void Null_value_for_an_unknown_key_is_treated_as_absent()
    {
        var result = _processor.Process(Doc("""{"bogus":null}"""), SampleTemplates.Vended(), FakeContext.Default);
        Assert.True(result.IsValid);
        Assert.False(result.Document.Values.ContainsKey("bogus"));
    }

    [Fact]
    public void Omitted_unknown_type_value_is_carried_forward()
    {
        List<FieldDefinition> extra = [new() { Key = "legacy", Section = "overview", Label = "Legacy", Type = "hologram" }];
        var previous = Doc("""{"legacy":{"beam":1}}""", extra);
        var result = _processor.Process(Doc("{}", extra), SampleTemplates.Vended(), FakeContext.Default, previous);
        Assert.True(result.IsValid);
        Assert.Equal(1, result.Document.Values["legacy"]!["beam"]!.GetValue<int>());
        Assert.NotSame(previous.Values["legacy"], result.Document.Values["legacy"]);
    }

    [Fact]
    public void Omitted_unknown_type_template_field_value_is_carried_forward()
    {
        var template = SampleTemplates.WithVendorSection(SampleTemplates.Field("legacy", "hologram"));
        var previous = Doc("""{"legacy":{"beam":1}}""");
        var result = _processor.Process(Doc("{}"), template, FakeContext.Default, previous);
        Assert.True(result.IsValid);
        Assert.Equal(1, result.Document.Values["legacy"]!["beam"]!.GetValue<int>());
    }

    [Fact]
    public void Removing_an_unknown_type_record_only_field_drops_its_value()
    {
        List<FieldDefinition> extra = [new() { Key = "legacy", Section = "overview", Label = "Legacy", Type = "hologram" }];
        var previous = Doc("""{"legacy":{"beam":1}}""", extra);
        var result = _processor.Process(Doc("{}"), SampleTemplates.Vended(), FakeContext.Default, previous);
        Assert.True(result.IsValid);
        Assert.False(result.Document.Values.ContainsKey("legacy"));
    }
}
