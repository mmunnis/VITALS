using Vitals.Core.Fields;
using Vitals.Core.Records;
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

    [Fact]
    public void Broken_record_structure_does_not_throw()
    {
        var document = RecordDocument.FromJson("""{"values":{"vendorName":"Northwind"},"extraSections":[null],"extraFields":[null,{"key":null,"label":null,"section":null,"type":null}]}""");
        var projection = _projector.Project(document, SampleTemplates.Vended());
        Assert.Contains(projection.SearchTexts, t => t.FieldKey == "vendorName");
    }
}
