using System.Text.Json.Nodes;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Records;
using Vitals.Data.Templates;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Templates;

public sealed class TemplateReviewTests : RecordTestBase
{
    private TemplateReviewService Reviews(VitalsDbContext db) => new(db, Registry, Templates(db));

    private static FieldDefinition Field(string key, string label, string type = "text", string? settings = null, int order = 10) => new()
    {
        Key = key,
        Section = "vendor",
        Label = label,
        Type = type,
        Order = order,
        Settings = settings is null ? null : JsonNode.Parse(settings)!.AsObject(),
    };

    /// <summary>
    /// Version 2's draft: Renewal date removed; Maintenance window and Escalation contacts added; Vendor name 10 characters
    /// at most; Upstream system allows only "integrates with".
    /// </summary>
    private static TemplateDefinition Draft() => new()
    {
        Sections = [new SectionDefinition { Key = "vendor", Title = "Vendor", Order = 40 }],
        Fields =
        [
            Field("vendorName", "Vendor name", settings: """{"maxLength":10}"""),
            Field("certificates", "Certificates", "list", """{"itemType":"certificate"}""", 30),
            Field("upstream", "Upstream system", "recordLink", """{"linkTypes":["integrates-with"]}""", 40),
            Field("maintenanceWindow", "Maintenance window", order: 50),
            Field("escalationContacts", "Escalation contacts", "list", """{"itemType":"contact"}""", 60),
        ],
    };

    private async Task<(RecordDetails Harbor, RecordDetails Keystone)> RecordsAsync()
    {
        var keystone = await CreateSystemAsync(SystemInput("Keystone Access", """{"vendorName":"Keystone Identity Partners","renewalDate":"2027-01-31"}"""));
        var harbor = await CreateSystemAsync(SystemInput("Harbor HR") with
        {
            Document = new RecordDocument
            {
                Values = JsonNode.Parse($$"""{"vendorName":"Northwind","upstream":{"recordId":"{{keystone.Id}}","linkType":"depends-on"},"maintenanceWindow":"Sundays 02:00–04:00"}""")!.AsObject(),
                ExtraFields = [Field("maintenanceWindow", "Maintenance window", order: 90)],
            },
        });
        await CreateSystemAsync(SystemInput("Permit Portal"));
        return (harbor, keystone);
    }

    [Fact]
    public async Task The_review_says_what_each_change_does_to_the_records()
    {
        var (harbor, keystone) = await RecordsAsync();
        await using var db = Context();
        Assert.True((await Templates(db).SaveDraftAsync(SystemTemplateId, null, Draft())).IsOk);

        var review = (await Reviews(db).ReviewAsync(SystemTemplateId)).Value!;

        Assert.Equal((1, 2, "Vended System"), (review.FromVersion, review.ToVersion, review.Template.Name));
        Assert.Equal([new VersionCount(1, 3)], review.Template.Records);
        Assert.Contains(review.Base!.Fields, f => f.Key == "renewalDate");
        Assert.Contains(review.Draft.Fields, f => f.Key == "longDescription");
        Assert.Empty(review.Problems);
        Assert.Null(review.Newer);
        Assert.Equal(["vendorName", "upstream", "maintenanceWindow", "renewalDate"], review.Fields.Select(f => f.Key));

        var vendorName = review.Fields[0];
        Assert.Equal(("Keystone Access", "Must be 10 characters or fewer."), (Assert.Single(vendorName.Problems).Record.Name, vendorName.Problems[0].Message));
        var upstream = review.Fields[1];
        Assert.Equal((harbor.Id, "This field doesn’t allow this link type. Choose one it allows."), (Assert.Single(upstream.Problems).Record.Id, upstream.Problems[0].Message));
        var window = review.Fields[2];
        var own = Assert.Single(window.OwnFields);
        Assert.Equal(("Harbor HR", true, "Sundays 02:00–04:00", 1), (own.Record.Name, own.SameShape, own.Value!.GetValue<string>(), window.OwnFieldCount));
        var renewal = review.Fields[3];
        Assert.Equal([keystone.Id], renewal.WithValue.Select(r => r.Id));
        Assert.Equal(1, renewal.WithValueCount);
        Assert.Equal((RecordKind.System, (string?)null), (renewal.WithValue[0].Kind, renewal.WithValue[0].SystemName));
    }

    [Fact]
    public async Task The_review_brings_the_version_published_meanwhile_and_what_bringing_it_in_does()
    {
        await using var db = Context();
        var opened = (await Templates(db).GetDraftAsync(SystemTemplateId)).Value!;
        var mine = opened.Base! with { Fields = [.. opened.Base!.Fields.Where(f => f.Key != "upstream")] };
        Assert.True((await Templates(db).SaveDraftAsync(SystemTemplateId, null, mine)).IsOk);
        var theirs = Definition(SystemDefinition) with { Fields = [.. Definition(SystemDefinition).Fields, Field("dataClassification", "Data classification", order: 70)] };
        Assert.True((await Templates(db).SaveNewVersionAsync(SystemTemplateId, 1, theirs)).IsOk);

        var review = (await Reviews(db).ReviewAsync(SystemTemplateId)).Value!;

        Assert.Equal((1, 2), (review.FromVersion, review.ToVersion));
        var newer = review.Newer!;
        Assert.Equal((2, "Michael Munnis", TestData.Now), (newer.Version, newer.PublishedBy, newer.PublishedAt));
        Assert.Contains(newer.Definition.Fields, f => f.Key == "dataClassification");
        Assert.Equal([("dataClassification", MergeChange.Added)], newer.Notes.Select(n => (n.Key, n.Change)));
    }

    [Fact]
    public async Task There_is_nothing_to_review_without_a_draft()
    {
        await using var db = Context();

        var none = await Reviews(db).ReviewAsync(SystemTemplateId);
        var missing = await Reviews(db).ReviewAsync(Guid.NewGuid());

        Assert.Equal((OperationStatus.NotFound, "This template has no draft."), (none.Status, none.Message));
        Assert.Equal((OperationStatus.NotFound, "This template does not exist."), (missing.Status, missing.Message));
    }
}
