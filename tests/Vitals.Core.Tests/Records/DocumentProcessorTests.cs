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
        var previous = Doc("{}", extra);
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
}
