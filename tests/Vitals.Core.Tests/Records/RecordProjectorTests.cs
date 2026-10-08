using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Core.Tests.Support;

namespace Vitals.Core.Tests.Records;

public class RecordProjectorTests
{
    private readonly RecordProjector _projector = new(F.Registry);

    [Fact]
    public void Collects_watched_dates_wherever_they_live()
    {
        var certificateId = Guid.NewGuid();
        var secretId = Guid.NewGuid();
        var document = new RecordDocument
        {
            Values = F.Obj($$"""{"renewalDate":"2027-06-30","certificates":[{"id":"{{certificateId}}","subject":"harbor.riverton.gov","expiresOn":"2026-10-15"}],"secrets":[{"id":"{{secretId}}","name":"svc_harbor_sftp","expiresOn":"2026-10-31"}]}"""),
        };

        var projection = _projector.Project(document, SampleTemplates.Vended());

        Assert.Contains(new WatchedDate("certificates", certificateId, WatchKind.Certificate, "harbor.riverton.gov", new DateOnly(2026, 10, 15)), projection.WatchedDates);
        Assert.Contains(new WatchedDate("secrets", secretId, WatchKind.Secret, "svc_harbor_sftp", new DateOnly(2026, 10, 31)), projection.WatchedDates);
        Assert.Contains(new WatchedDate("renewalDate", null, WatchKind.Date, "Renewal date", new DateOnly(2027, 6, 30)), projection.WatchedDates);
    }

    [Fact]
    public void Collects_index_terms_with_their_field()
    {
        var document = new RecordDocument
        {
            Values = F.Obj("""{"environments":[{"host":"HRAPP-P01.corp.riverton.gov","ips":["10.20.4.11"],"environment":"Production"}],"serviceNowCi":{"externalId":"CI0004127"}}"""),
        };

        var terms = _projector.Project(document, SampleTemplates.Vended()).IndexTerms;

        Assert.Contains(new FieldIndexTerm("environments", IndexTermKind.Host, "hrapp-p01.corp.riverton.gov"), terms);
        Assert.Contains(new FieldIndexTerm("environments", IndexTermKind.Ip, "10.20.4.11"), terms);
        Assert.Contains(new FieldIndexTerm("environments", IndexTermKind.Environment, "production"), terms);
        Assert.Contains(new FieldIndexTerm("serviceNowCi", IndexTermKind.ExternalId, "ci0004127"), terms);
    }

    [Fact]
    public void Search_text_carries_field_key_and_label()
    {
        var document = new RecordDocument { Values = F.Obj("""{"vendorName":"Northwind Cloud Systems","secrets":[{"name":"svc_harbor_sftp"}]}""") };
        var texts = _projector.Project(document, SampleTemplates.Vended()).SearchTexts;
        Assert.Contains(new FieldSearchText("vendorName", "Vendor name", "Northwind Cloud Systems", SearchWeight.Short), texts);
        Assert.Contains(texts, t => t.FieldKey == "secrets" && t.Text == "svc_harbor_sftp");
    }

    [Fact]
    public void Duplicate_index_terms_are_collapsed()
    {
        var document = new RecordDocument
        {
            Values = F.Obj("""{"environments":[{"host":"a","environment":"Production"},{"host":"b","environment":"Production"}]}"""),
        };
        Assert.Single(_projector.Project(document, SampleTemplates.Vended()).IndexTerms, t => t.Kind == IndexTermKind.Environment);
    }

    [Theory]
    [InlineData("""{}""", new[] { "supportContacts", "vendorName" })]
    [InlineData("""{"vendorName":"Northwind","supportContacts":[]}""", new[] { "supportContacts" })]
    [InlineData("""{"vendorName":"Northwind","supportContacts":[{"name":"HRIS Team"}]}""", new string[0])]
    [InlineData("""{"vendorName":" ","supportContacts":null}""", new[] { "supportContacts", "vendorName" })]
    public void Required_fields_left_empty_are_listed_as_the_save_reports_them(string valuesJson, string[] keys)
    {
        var template = WithRequiredContacts();
        var document = new DocumentProcessor(F.Registry).Process(new RecordDocument { Values = F.Obj(valuesJson) }, template, FakeContext.Default);

        var missing = _projector.Project(document.Document, template).MissingRequired;

        Assert.Equal(keys, missing.Select(m => m.FieldKey));
        Assert.Equal(document.MissingRequired, missing.Select(m => m.FieldKey));
    }

    [Fact]
    public void A_missing_field_carries_its_label()
    {
        var missing = _projector.Project(new RecordDocument(), WithRequiredContacts()).MissingRequired;

        Assert.Equal([new MissingField("supportContacts", "Support contacts"), new MissingField("vendorName", "Vendor name")], missing);
    }

    [Fact]
    public void Support_contacts_are_read_in_order_with_their_email_in_lower_case()
    {
        var document = new RecordDocument
        {
            Values = F.Obj("""
                {"supportContacts":[
                  {"name":"Dana Whitfield","email":"Dana.Whitfield@Riverton.example","isInternal":true},
                  {"name":"Northwind Support Desk","directoryUrl":"https://support.northwind.example","isInternal":false},
                  {"name":" HRIS Team ","email":"hris@riverton.example","isInternal":true},
                  {"role":"Nobody in particular"},
                  {"email":"oncall@riverton.example"}
                ]}
                """),
        };

        var contacts = _projector.Project(document, SampleTemplates.Vended()).SupportContacts;

        Assert.Equal(
            [
                new SupportContact("Dana Whitfield", "dana.whitfield@riverton.example", true),
                new SupportContact("Northwind Support Desk", null, false),
                new SupportContact("HRIS Team", "hris@riverton.example", true),
                new SupportContact(null, "oncall@riverton.example", false),
            ],
            contacts);
    }

    [Fact]
    public void A_record_without_support_contacts_has_none()
    {
        Assert.Empty(_projector.Project(new RecordDocument { Values = F.Obj("""{"supportContacts":"not a list"}""") }, SampleTemplates.Vended()).SupportContacts);
        Assert.Empty(_projector.Project(new RecordDocument(), SampleTemplates.Vended()).SupportContacts);
    }

    /// <summary>The Vended sample with support contacts required, as the seeded system templates have them.</summary>
    private static TemplateDefinition WithRequiredContacts()
    {
        var template = SampleTemplates.Vended();
        return template with
        {
            Fields =
            [
                new FieldDefinition { Key = "supportContacts", Section = "supportContacts", Label = "Support contacts", Type = "list", Settings = new JsonObject { ["itemType"] = "contact" }, Required = true, Order = 10 },
                .. template.Fields,
            ],
        };
    }

    [Fact]
    public void Broken_record_structure_does_not_throw()
    {
        var document = RecordDocument.FromJson("""{"values":{"vendorName":"Northwind"},"extraSections":[null],"extraFields":[null,{"key":null,"label":null,"section":null,"type":null}]}""");
        var projection = _projector.Project(document, SampleTemplates.Vended());
        Assert.Contains(projection.SearchTexts, t => t.FieldKey == "vendorName");
    }
}
