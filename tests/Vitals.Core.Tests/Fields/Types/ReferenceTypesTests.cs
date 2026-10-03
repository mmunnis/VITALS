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
    public void Link_type_must_be_known()
    {
        var target = Guid.NewGuid();
        var context = FakeContext.Default;
        context.Records.Add(target);
        var value = _type.Normalize(F.J($$"""{"recordId":"{{target}}","linkType":"haunts"}"""), F.Def("recordLink"));
        Assert.Equal("values.f.linkType", Assert.Single(_type.Validate(value, F.Def("recordLink"), F.P, context)).Path);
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
    public void External_id_is_indexed()
    {
        var value = _type.Normalize(F.J("""{"externalId":"CI0004127"}"""), _ci);
        Assert.Equal(IndexTerm.Of(IndexTermKind.ExternalId, "CI0004127"), Assert.Single(_type.GetIndexTerms(value, _ci)));
    }
}
