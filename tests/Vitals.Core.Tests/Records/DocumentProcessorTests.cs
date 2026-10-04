using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;
using Vitals.Core.Records;
using Vitals.Core.Templates;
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

    private const string HologramList = """{"itemType":"hologram"}""";
    private const string HologramTable = """{"columns":[{"key":"port","label":"Port","type":"number"},{"key":"shape","label":"Shape","type":"hologram"}]}""";

    /// <summary>A build that has list, table, text and number, but not the "hologram" type that stored templates mention.</summary>
    private static DocumentProcessor ProcessorWithoutHolograms()
    {
        var registry = new FieldTypeRegistry();
        registry.Add(new TextFieldType());
        registry.Add(new NumberFieldType());
        registry.Add(new ListFieldType(registry));
        registry.Add(new TableFieldType(registry));
        return new DocumentProcessor(registry);
    }

    private static TemplateDefinition TemplateWith(string type, string settingsJson) => new()
    {
        Fields =
        [
            new FieldDefinition { Key = "things", Section = "overview", Label = "Things", Type = type, Settings = F.Obj(settingsJson) },
            new FieldDefinition { Key = "name", Section = "overview", Label = "Name", Type = "text" },
        ],
    };

    private const string StoredList = """[{"id":"6f1c7a52-0c2a-4f55-9f43-0b9d6f0d2a11","shape":"cube"}]""";
    private const string StoredTable = """[{"id":"6f1c7a52-0c2a-4f55-9f43-0b9d6f0d2a11","port":443,"shape":"cube"}]""";

    public static TheoryData<string, string, string> PartlyUnknownFields() => new()
    {
        { "list", HologramList, StoredList },
        { "table", HologramTable, StoredTable },
    };

    [Theory]
    [MemberData(nameof(PartlyUnknownFields))]
    public void A_value_this_build_cannot_fully_understand_is_kept_when_the_client_omits_it(string type, string settings, string stored)
    {
        var template = TemplateWith(type, settings);
        var previous = Doc($$"""{"things":{{stored}}}""");

        var result = ProcessorWithoutHolograms().Process(Doc("""{"name":"  Harbor  "}"""), template, FakeContext.Default, previous);

        Assert.True(result.IsValid);
        Assert.Equal(stored, result.Document.Values["things"]!.ToJsonString());
        Assert.Equal("Harbor", result.Document.Values["name"]!.GetValue<string>());
    }

    [Theory]
    [MemberData(nameof(PartlyUnknownFields))]
    public void A_value_this_build_cannot_fully_understand_ignores_what_the_client_sends(string type, string settings, string stored)
    {
        var template = TemplateWith(type, settings);
        var previous = Doc($$"""{"things":{{stored}}}""");
        var incoming = Doc("""{"things":[{"port":1,"shape":"sphere","junk":"x"}]}""");

        var result = ProcessorWithoutHolograms().Process(incoming, template, FakeContext.Default, previous);

        Assert.True(result.IsValid);
        Assert.Equal(stored, result.Document.Values["things"]!.ToJsonString());
    }

    [Theory]
    [MemberData(nameof(PartlyUnknownFields))]
    public void A_value_this_build_cannot_fully_understand_is_dropped_when_nothing_is_stored(string type, string settings, string stored)
    {
        _ = stored;
        var template = TemplateWith(type, settings);
        var incoming = Doc("""{"things":[{"port":1,"shape":"sphere"}]}""");

        var result = ProcessorWithoutHolograms().Process(incoming, template, FakeContext.Default);

        Assert.True(result.IsValid);
        Assert.False(result.Document.Values.ContainsKey("things"));
    }

    [Theory]
    [MemberData(nameof(PartlyUnknownFields))]
    public void A_stored_record_only_field_this_build_cannot_fully_understand_does_not_block_saving(string type, string settings, string stored)
    {
        List<FieldDefinition> extra = [new() { Key = "legacy", Section = "overview", Label = "Legacy", Type = type, Settings = F.Obj(settings) }];
        var previous = Doc($$"""{"legacy":{{stored}}}""", extra);

        var result = ProcessorWithoutHolograms().Process(Doc("{}", extra), new TemplateDefinition(), FakeContext.Default, previous);

        Assert.True(result.IsValid);
        Assert.Equal(stored, result.Document.Values["legacy"]!.ToJsonString());
    }

    [Theory]
    [MemberData(nameof(PartlyUnknownFields))]
    public void A_new_record_only_field_this_build_cannot_fully_understand_is_rejected(string type, string settings, string stored)
    {
        _ = stored;
        List<FieldDefinition> extra = [new() { Key = "legacy", Section = "overview", Label = "Legacy", Type = type, Settings = F.Obj(settings) }];

        var result = ProcessorWithoutHolograms().Process(Doc("{}", extra), new TemplateDefinition(), FakeContext.Default);

        Assert.StartsWith("extraFields[0].settings", Assert.Single(result.Errors).Path);
    }

    [Fact]
    public void A_stored_record_only_field_this_build_understands_still_has_its_settings_checked()
    {
        List<FieldDefinition> extra = [new() { Key = "legacy", Section = "overview", Label = "Legacy", Type = "text", Settings = F.Obj("""{"bogus":1}""") }];
        var previous = Doc("""{"legacy":"kept"}""", extra);

        var result = ProcessorWithoutHolograms().Process(Doc("""{"legacy":"kept"}""", extra), new TemplateDefinition(), FakeContext.Default, previous);

        Assert.Equal("extraFields[0].settings.bogus", Assert.Single(result.Errors).Path);
    }

    [Fact]
    public void Adding_an_unknown_column_type_and_bad_settings_to_an_understood_stored_table_is_rejected()
    {
        List<FieldDefinition> before = [new() { Key = "legacy", Section = "overview", Label = "Legacy", Type = "table", Settings = F.Obj("""{"columns":[{"key":"port","label":"Port","type":"number"}]}""") }];
        List<FieldDefinition> after = [new() { Key = "legacy", Section = "overview", Label = "Legacy", Type = "table", Settings = F.Obj("""{"columns":[{"key":"id","label":"","type":"number"},{"key":"shape","label":"Shape","type":"hologram"}],"bogus":1}""") }];
        var stored = """[{"id":"6f1c7a52-0c2a-4f55-9f43-0b9d6f0d2a11","port":443}]""";
        var previous = Doc($$"""{"legacy":{{stored}}}""", before);

        var result = ProcessorWithoutHolograms().Process(Doc("{}", after), new TemplateDefinition(), FakeContext.Default, previous);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Path.StartsWith("extraFields[0].settings", StringComparison.Ordinal));
        Assert.Equal(stored, previous.Values["legacy"]!.ToJsonString());
    }

    [Theory]
    [InlineData("list", HologramList, """{"itemType":"hologram"}""", StoredList)]
    [InlineData("table", HologramTable, """{"columns":[{"type":"number","label":"Port","key":"port"},{"type":"hologram","label":"Shape","key":"shape"}]}""", StoredTable)]
    public void Resending_unchanged_settings_with_properties_in_another_order_is_accepted(string type, string stored, string reordered, string value)
    {
        List<FieldDefinition> before = [new() { Key = "legacy", Section = "overview", Label = "Legacy", Type = type, Settings = F.Obj(stored) }];
        List<FieldDefinition> after = [new() { Key = "legacy", Section = "overview", Label = "Legacy", Type = type, Settings = F.Obj(reordered) }];
        var previous = Doc($$"""{"legacy":{{value}}}""", before);

        var result = ProcessorWithoutHolograms().Process(Doc("{}", after), new TemplateDefinition(), FakeContext.Default, previous);

        Assert.True(result.IsValid);
        Assert.Equal(value, result.Document.Values["legacy"]!.ToJsonString());
    }

    [Fact]
    public void Changing_a_known_column_of_a_stored_table_with_an_unknown_column_is_rejected()
    {
        List<FieldDefinition> before = [new() { Key = "legacy", Section = "overview", Label = "Legacy", Type = "table", Settings = F.Obj(HologramTable) }];
        List<FieldDefinition> after = [new() { Key = "legacy", Section = "overview", Label = "Legacy", Type = "table", Settings = F.Obj("""{"columns":[{"key":"port","label":"Port number","type":"number"},{"key":"shape","label":"Shape","type":"hologram"}]}""") }];
        var previous = Doc($$"""{"legacy":{{StoredTable}}}""", before);

        var result = ProcessorWithoutHolograms().Process(Doc("{}", after), new TemplateDefinition(), FakeContext.Default, previous);

        Assert.False(result.IsValid);
        Assert.StartsWith("extraFields[0].settings", result.Errors[0].Path);
    }

    [Fact]
    public void A_list_with_a_known_item_type_still_takes_the_client_value()
    {
        var template = TemplateWith("list", """{"itemType":"text"}""");
        var previous = Doc("""{"things":["old"]}""");

        var result = ProcessorWithoutHolograms().Process(Doc("""{"things":["new"]}"""), template, FakeContext.Default, previous);

        Assert.Equal("""["new"]""", result.Document.Values["things"]!.ToJsonString());
    }
}
