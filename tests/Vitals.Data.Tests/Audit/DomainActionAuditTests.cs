using System.Text.Json.Nodes;
using Vitals.Data.Entities;
using Vitals.Data.Reviews;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Audit;

public sealed class DomainActionAuditTests : RecordTestBase
{
    private const string Version2 = """
        {
          "sections": [ { "key": "vendor", "title": "Vendor", "order": 40 } ],
          "fields": [
            { "key": "vendorName", "section": "vendor", "label": "Vendor name", "type": "text", "required": true, "order": 10 },
            { "key": "contractNumber", "section": "vendor", "label": "Contract number", "type": "text", "order": 50 }
          ]
        }
        """;

    [Fact]
    public async Task Archiving_a_system_records_archive_for_it_and_each_component_and_restoring_records_restore()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        await using (var db = Context())
        {
            Assert.True((await Records(db).ArchiveAsync(system.Id)).IsOk);
        }

        await using (var db = Context())
        {
            Assert.True((await Records(db).RestoreAsync(system.Id)).IsOk);
        }

        var events = await AuditEventsAsync();
        var archived = events.Where(e => e.Action == AuditAction.Archive).ToList();
        Assert.Equal(new[] { system.Id, feed.Id }.Order(), archived.Select(e => e.RecordId!.Value).Order());
        Assert.All(archived, e => Assert.True(Changes(e)["isArchived"]!["new"]!.GetValue<bool>()));
        Assert.Equal(new[] { system.Id, feed.Id }.Order(), events.Where(e => e.Action == AuditAction.Restore).Select(e => e.RecordId!.Value).Order());
        Assert.DoesNotContain(events, e => e.Action == AuditAction.Update && e.EntityType is "System" or "Component");
    }

    [Fact]
    public async Task An_upgrade_records_upgrade_template_with_the_version_and_the_values_it_moved()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: """{"vendorName":"Northwind","renewalDate":"2027-01-31"}"""));
        await using (var db = Context())
        {
            Assert.True((await Templates(db).SaveNewVersionAsync(SystemTemplateId, 1, Definition(Version2))).IsOk);
        }

        await using (var db = Context())
        {
            Assert.True((await Records(db).UpgradeTemplateAsync(system.Id, system.ConcurrencyStamp)).IsOk);
        }

        var upgraded = Assert.Single(await AuditEventsAsync(), e => e.Action == AuditAction.UpgradeTemplate);
        var changes = Changes(upgraded);
        Assert.Equal((1, 2), (changes["templateVersion"]!["old"]!.GetValue<int>(), changes["templateVersion"]!["new"]!.GetValue<int>()));
        Assert.Equal("renewalDate", changes["document"]!["extraFields"]!["new"]![0]!["key"]!.GetValue<string>());
        Assert.Null(changes["document"]!["values"]);
    }

    [Fact]
    public async Task A_review_records_review_for_the_review_and_for_the_records_dates()
    {
        var system = await CreateSystemAsync();
        Clock.Advance(TimeSpan.FromDays(10));
        await using (var db = Context())
        {
            Assert.True((await new ReviewService(db, TestServices.ReviewSchedule(db), Clock, User).AddAsync(system.Id, "Checked contacts.")).IsOk);
        }

        var reviews = (await AuditEventsAsync()).Where(e => e.Action == AuditAction.Review).ToList();
        Assert.Equal(["Review", "System"], reviews.Select(e => e.EntityType).Order(StringComparer.Ordinal));
        Assert.All(reviews, e => Assert.Equal(system.Id, e.RecordId));
        Assert.Equal("Checked contacts.", Changes(reviews.Single(e => e.EntityType == "Review"))["note"]!["new"]!.GetValue<string>());
        Assert.NotNull(Changes(reviews.Single(e => e.EntityType == "System"))["nextReviewDue"]!["new"]);
    }

    [Fact]
    public async Task Archiving_a_template_records_archive()
    {
        Guid templateId;
        await using (var db = Context())
        {
            templateId = await AddTemplateAsync(db, "Scheduled Job", TemplateAppliesTo.Component, ComponentDefinition);
        }

        await using (var db = Context())
        {
            Assert.True((await Templates(db).ArchiveAsync(templateId)).IsOk);
        }

        Assert.Single(await AuditEventsAsync(), e => e.EntityType == "Template" && e.EntityId == templateId.ToString() && e.Action == AuditAction.Archive);
    }

    [Fact]
    public async Task Review_dates_moved_by_a_class_change_are_audited_on_each_component()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        await using (var db = Context())
        {
            Assert.True((await Records(db).UpdateAsync(system.Id, Edit(system) with { ClassCode = "B" })).IsOk);
        }

        var component = Assert.Single(await AuditEventsAsync(), e => e.EntityType == "Component" && e.Action == AuditAction.Update);
        Assert.Equal(feed.Id, component.RecordId);
        Assert.Equal(["nextReviewDue"], Changes(component).Select(p => p.Key));
    }

    private static JsonObject Changes(AuditEventEntity audit) => JsonNode.Parse(audit.Changes)!.AsObject();
}
