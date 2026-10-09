using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Fields.Types;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Fields.Types;

public class AttachmentFieldTypeTests
{
    private readonly AttachmentFieldType _type = new();

    [Fact]
    public void Attachments_must_belong_to_the_record()
    {
        var mine = Guid.NewGuid();
        var other = Guid.NewGuid();
        var context = FakeContext.Default;
        context.Attachments.Add(mine);
        var value = _type.Normalize(F.J($$"""{"attachmentIds":["{{mine}}","{{other}}","{{mine}}"]}"""), F.Def("attachment"));
        Assert.Equal(2, value!["attachmentIds"]!.AsArray().Count);
        var error = Assert.Single(_type.Validate(value, F.Def("attachment"), F.P, context));
        Assert.Equal("values.f.attachmentIds[1]", error.Path);
    }

    [Fact]
    public void No_attachments_is_no_value()
    {
        Assert.Null(_type.Normalize(F.J("""{"attachmentIds":[]}"""), F.Def("attachment")));
        Assert.Null(_type.Normalize(F.J("{}"), F.Def("attachment")));
        Assert.Null(_type.Normalize(F.J("""{"attachmentIds":null}"""), F.Def("attachment")));
    }

    [Fact]
    public void Different_spellings_of_the_same_id_collapse_to_one_canonical_id()
    {
        var id = Guid.NewGuid();
        var json = $$"""{"attachmentIds":["{{id}}","{{{id}}}","{{id:N}}","{{id.ToString().ToUpperInvariant()}}"]}""";
        var value = _type.Normalize(F.J(json), F.Def("attachment"));
        var ids = value!["attachmentIds"]!.AsArray();
        Assert.Equal(id.ToString(), Assert.Single(ids)!.GetValue<string>());
    }

    [Fact]
    public void Items_that_are_not_ids_are_kept_so_validation_can_report_them()
    {
        var mine = Guid.NewGuid();
        var context = FakeContext.Default;
        context.Attachments.Add(mine);
        var value = _type.Normalize(F.J($$"""{"attachmentIds":["{{mine}}","not-an-id",5]}"""), F.Def("attachment"));
        Assert.Equal(3, value!["attachmentIds"]!.AsArray().Count);
        var errors = _type.Validate(value, F.Def("attachment"), F.P, context).ToList();
        Assert.Equal(new[] { "values.f.attachmentIds[1]", "values.f.attachmentIds[2]" }, errors.Select(e => e.Path));
        Assert.All(errors, e => Assert.Equal("Expected an attachment id.", e.Message));
    }
}

public class RecordLinkFieldTypeTests
{
    private readonly RecordLinkFieldType _type = new();

    [Fact]
    public void Linked_record_must_exist()
    {
        var value = _type.Normalize(F.J($$"""{"recordId":"{{Guid.NewGuid()}}"}"""), F.Def("recordLink"));
        var error = Assert.Single(_type.Validate(value, F.Def("recordLink"), F.P, FakeContext.Default));
        Assert.Equal("values.f.recordId", error.Path);
        Assert.Equal("The linked system or component no longer exists.", error.Message);
    }

    [Fact]
    public void Record_id_is_stored_in_canonical_lowercase_form()
    {
        var id = Guid.NewGuid();
        var value = _type.Normalize(F.J($$"""{"recordId":"{{{id.ToString().ToUpperInvariant()}}}"}"""), F.Def("recordLink"));
        Assert.Equal(id.ToString(), value!["recordId"]!.GetValue<string>());
        var other = _type.Normalize(F.J("""{"recordId":"not-a-guid"}"""), F.Def("recordLink"));
        Assert.Equal("not-a-guid", other!["recordId"]!.GetValue<string>());
    }

    [Fact]
    public void Wrong_typed_link_type_is_reported()
    {
        var target = Guid.NewGuid();
        var context = FakeContext.Default;
        context.Records.Add(target);
        var value = _type.Normalize(F.J($$"""{"recordId":"{{target}}","linkType":5}"""), F.Def("recordLink"));
        var error = Assert.Single(_type.Validate(value, F.Def("recordLink"), F.P, context));
        Assert.Equal("values.f.linkType", error.Path);
        Assert.Equal("Expected text.", error.Message);
    }

    [Fact]
    public void Link_type_must_be_known()
    {
        var target = Guid.NewGuid();
        var context = FakeContext.Default;
        context.Records.Add(target);
        var value = _type.Normalize(F.J($$"""{"recordId":"{{target}}","linkType":"haunts"}"""), F.Def("recordLink"));
        Assert.Equal("values.f.linkType", Assert.Single(_type.Validate(value, F.Def("recordLink"), F.P, context)).Path);
    }

    [Fact]
    public void A_field_can_allow_only_some_link_types()
    {
        var target = Guid.NewGuid();
        var context = FakeContext.Default;
        context.Records.Add(target);
        var definition = F.Def("recordLink", """{"linkTypes":["depends-on","Integrates-With"]}""");

        var allowed = _type.Normalize(F.J($$"""{"recordId":"{{target}}","linkType":"integrates-with"}"""), definition);
        var untyped = _type.Normalize(F.J($$"""{"recordId":"{{target}}"}"""), definition);
        var other = _type.Normalize(F.J($$"""{"recordId":"{{target}}","linkType":"replaced-by"}"""), definition);
        var anyField = _type.Normalize(F.J($$"""{"recordId":"{{target}}","linkType":"replaced-by"}"""), F.Def("recordLink"));

        Assert.Empty(_type.Validate(allowed, definition, F.P, context));
        Assert.Empty(_type.Validate(untyped, definition, F.P, context));
        Assert.Empty(_type.Validate(anyField, F.Def("recordLink"), F.P, context));
        var error = Assert.Single(_type.Validate(other, definition, F.P, context));
        Assert.Equal(("values.f.linkType", "This field doesn’t allow this link type. Choose one it allows."), (error.Path, error.Message));
    }

    [Theory]
    [InlineData("""{"linkTypes":["depends-on"]}""", null, null)]
    [InlineData("""{}""", null, null)]
    [InlineData("""{"linkTypes":[]}""", "s.linkTypes", "Allow at least one link type, or leave the setting out to allow them all.")]
    [InlineData("""{"linkTypes":["depends-on","DEPENDS-ON"]}""", "s.linkTypes[1]", "This link type is listed twice.")]
    [InlineData("""{"linkTypes":[" "]}""", "s.linkTypes[0]", "Choose a link type from the Link types list.")]
    [InlineData("""{"linkTypes":"depends-on"}""", "s.linkTypes", "This setting has the wrong type.")]
    [InlineData("""{"linkType":["depends-on"]}""", "s.linkType", "Unknown setting 'linkType'.")]
    public void The_allowed_link_types_are_checked(string settings, string? path, string? message)
    {
        var errors = _type.ValidateSettings(F.Obj(settings), FieldPath.Root("s")).ToList();

        if (path is null)
        {
            Assert.Empty(errors);
        }
        else
        {
            var error = Assert.Single(errors);
            Assert.Equal((path, message), (error.Path, error.Message));
        }
    }

    [Fact]
    public void A_field_allows_at_most_fifty_link_types()
    {
        var codes = string.Join(",", Enumerable.Range(1, RecordLinkFieldType.MaxLinkTypes + 1).Select(i => $"\"type-{i}\""));
        var tooLong = $$"""{"linkTypes":["{{new string('a', RecordLinkFieldType.MaxCodeLength + 1)}}"]}""";

        Assert.Equal("Allow at most 50 link types.", Assert.Single(_type.ValidateSettings(F.Obj($$"""{"linkTypes":[{{codes}}]}"""), FieldPath.Root("s"))).Message);
        Assert.Equal("s.linkTypes[0]", Assert.Single(_type.ValidateSettings(F.Obj(tooLong), FieldPath.Root("s"))).Path);
    }

    [Fact]
    public void Link_type_is_an_index_term_so_lookups_can_tell_it_is_in_use()
    {
        var value = _type.Normalize(F.J($$"""{"recordId":"{{Guid.NewGuid()}}","linkType":" Depends-On "}"""), F.Def("recordLink"));

        Assert.Equal(IndexTerm.Of(IndexTermKind.LinkType, "depends-on"), Assert.Single(_type.GetIndexTerms(value, F.Def("recordLink"))));
    }

    [Fact]
    public void A_link_without_a_link_type_has_no_index_terms()
    {
        var value = _type.Normalize(F.J($$"""{"recordId":"{{Guid.NewGuid()}}"}"""), F.Def("recordLink"));

        Assert.Empty(_type.GetIndexTerms(value, F.Def("recordLink")));
    }

    [Fact]
    public void Link_types_in_a_list_of_links_are_index_terms()
    {
        var definition = F.Def("list", """{"itemType":"recordLink"}""");
        var list = F.Registry.Get("list");
        var value = list.Normalize(F.J($$"""[{"recordId":"{{Guid.NewGuid()}}","linkType":"depends-on"},{"recordId":"{{Guid.NewGuid()}}","linkType":"integrates-with"}]"""), definition);

        Assert.Equal(
            [IndexTerm.Of(IndexTermKind.LinkType, "depends-on"), IndexTerm.Of(IndexTermKind.LinkType, "integrates-with")],
            list.GetIndexTerms(value, definition));
    }
}

public class ExternalReferenceFieldTypeTests
{
    private readonly ExternalReferenceFieldType _type = new();
    private readonly FieldDefinition _ci = F.Def("externalReference", """{"source":"ServiceNow CI"}""", key: "serviceNowCi");

    [Fact]
    public void Source_is_filled_from_settings_and_does_not_count_as_a_value()
    {
        Assert.Null(_type.Normalize(F.J("""{"source":"ServiceNow CI"}"""), _ci));
        var value = Assert.IsType<JsonObject>(_type.Normalize(F.J("""{"externalId":"CI0004127","name":"Harbor HR Production"}"""), _ci));
        Assert.Equal("ServiceNow CI", value["source"]!.GetValue<string>());
        Assert.True(_type.HasValue(value, _ci));
    }

    [Fact]
    public void Id_is_required_once_name_or_url_is_filled()
    {
        var value = _type.Normalize(F.J("""{"name":"Harbor HR Production"}"""), _ci);
        var error = Assert.Single(_type.Validate(value, _ci, F.P, FakeContext.Default));
        Assert.Equal("values.f.externalId", error.Path);
    }

    [Fact]
    public void A_wrong_typed_id_is_reported_once()
    {
        var value = _type.Normalize(F.J("""{"externalId":5}"""), _ci);
        var error = Assert.Single(_type.Validate(value, _ci, F.P, FakeContext.Default));
        Assert.Equal("values.f.externalId", error.Path);
        Assert.Equal("Expected text.", error.Message);
    }

    [Fact]
    public void Source_setting_is_trimmed_before_it_is_copied()
    {
        var padded = F.Def("externalReference", """{"source":"  ServiceNow CI  "}""");
        var value = _type.Normalize(F.J("""{"externalId":"CI1"}"""), padded);
        Assert.Equal("ServiceNow CI", value!["source"]!.GetValue<string>());
    }

    [Fact]
    public void External_id_is_indexed()
    {
        var value = _type.Normalize(F.J("""{"externalId":"CI0004127"}"""), _ci);
        Assert.Equal(IndexTerm.Of(IndexTermKind.ExternalId, "CI0004127"), Assert.Single(_type.GetIndexTerms(value, _ci)));
    }
}
