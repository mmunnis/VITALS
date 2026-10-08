using Vitals.Core.Records;
using Vitals.Data.Audit;
using Vitals.Data.Dashboard;
using Vitals.Data.Entities;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Dashboard;

/// <summary>What "Recently updated by you" says a change was.</summary>
public class DashboardChangesTests
{
    private static readonly Guid EntryId = Guid.CreateVersion7();

    [Theory]
    [InlineData(AuditEntityTypes.System, AuditAction.Update, """{"document":{"values":{"vendorName":{"old":"A","new":"B"}}}}""", "Changed Vendor")]
    [InlineData(AuditEntityTypes.Component, AuditAction.Update, """{"name":{"old":"A","new":"B"},"ownerEmail":{"old":null,"new":"x@y.example"}}""", "Changed Identity")]
    [InlineData(AuditEntityTypes.System, AuditAction.Update, """{"shortDescription":{"old":"A","new":"B"},"document":{"values":{"certificates":{"old":[],"new":[]},"vendorName":{"old":"A","new":"B"}}}}""", "Changed Identity, Vendor and Certificates")]
    [InlineData(AuditEntityTypes.System, AuditAction.Update, """{"document":{"values":{"gone":{"old":"A","new":null}},"extraFields":{"old":[],"new":[]}}}""", "Changed its own fields")]
    [InlineData(AuditEntityTypes.System, AuditAction.Update, """{"nextReviewDue":{"old":"2026-12-01","new":"2027-03-01"}}""", "Changed the review date")]
    [InlineData(AuditEntityTypes.Component, AuditAction.Update, """{"parentComponentId":{"old":null,"new":"01a11c66-5450-721c-ae88-6ece9337b814"},"sortOrder":{"old":0,"new":2}}""", "Moved")]
    [InlineData(AuditEntityTypes.System, AuditAction.Update, """{}""", "Changed")]
    [InlineData(AuditEntityTypes.System, AuditAction.Create, """{"name":{"new":"Harbor HR"}}""", "Created")]
    [InlineData(AuditEntityTypes.System, AuditAction.Review, """{"lastReviewedAt":{"old":null,"new":"2026-10-03T14:30:00Z"}}""", "Marked as reviewed")]
    [InlineData(AuditEntityTypes.System, AuditAction.UpgradeTemplate, """{"templateVersion":{"old":1,"new":2}}""", "Moved to its template’s new version")]
    [InlineData(AuditEntityTypes.System, AuditAction.Restore, """{"isArchived":{"old":true,"new":false}}""", "Restored")]
    [InlineData(AuditEntityTypes.KnowledgeEntry, AuditAction.Create, """{"number":{"new":31},"title":{"new":"Export fails"}}""", "Added KB-0031")]
    [InlineData(AuditEntityTypes.KnowledgeEntry, AuditAction.Update, """{"title":{"old":"A","new":"B"}}""", "Changed KB-0042")]
    [InlineData(AuditEntityTypes.KnowledgeEntry, AuditAction.Delete, """{"number":{"old":7},"title":{"old":"Old"}}""", "Deleted KB-0007")]
    [InlineData(AuditEntityTypes.Link, AuditAction.Create, """{}""", "Added a link")]
    [InlineData(AuditEntityTypes.Link, AuditAction.Delete, """{}""", "Removed a link")]
    [InlineData(AuditEntityTypes.Attachment, AuditAction.Create, """{"fileName":{"new":"runbook.pdf"}}""", "Uploaded runbook.pdf")]
    [InlineData(AuditEntityTypes.Attachment, AuditAction.Delete, """{"fileName":{"old":"diagram.png"}}""", "Deleted diagram.png")]
    [InlineData(AuditEntityTypes.SecretValue, AuditAction.Create, """{"value":{"redacted":true}}""", "Stored a secret’s value")]
    [InlineData(AuditEntityTypes.SecretValue, AuditAction.Delete, """{"value":{"redacted":true}}""", "Cleared a secret’s value")]
    [InlineData(AuditEntityTypes.System, AuditAction.Update, "not json", "Changed")]
    public void A_change_is_said_in_a_few_words(string entityType, AuditAction action, string changes, string said) =>
        Assert.Equal(said, DashboardChanges.Describe([Event(entityType, action, changes)], Layout(), new Dictionary<Guid, long> { [EntryId] = 42 }));

    [Fact]
    public void A_records_own_event_speaks_for_the_save()
    {
        var review = Event(AuditEntityTypes.Review, AuditAction.Review, """{"note":{"new":"Checked."}}""");
        var record = Event(AuditEntityTypes.System, AuditAction.Review, """{"lastReviewedAt":{"old":null,"new":"2026-10-03T14:30:00Z"}}""");
        var entry = Event(AuditEntityTypes.KnowledgeEntry, AuditAction.Create, """{"number":{"new":3}}""");
        var update = Event(AuditEntityTypes.System, AuditAction.Update, """{"name":{"old":"A","new":"B"}}""");

        Assert.Equal("Marked as reviewed", DashboardChanges.Describe([review, record], Layout(), new Dictionary<Guid, long>()));
        Assert.Equal("Changed Identity", DashboardChanges.Describe([entry, update], Layout(), new Dictionary<Guid, long>()));
        Assert.Equal("Added KB-0003", DashboardChanges.Describe([entry], null, new Dictionary<Guid, long>()));
    }

    [Fact]
    public void Without_the_records_layout_sections_cant_be_named()
    {
        Assert.Equal(
            "Changed its own fields",
            DashboardChanges.Describe([Event(AuditEntityTypes.System, AuditAction.Update, """{"document":{"values":{"vendorName":{"old":"A","new":"B"}}}}""")], null, new Dictionary<Guid, long>()));
        Assert.Equal(
            "Changed a knowledge entry",
            DashboardChanges.Describe([Event(AuditEntityTypes.KnowledgeEntry, AuditAction.Update, "{}")], null, new Dictionary<Guid, long>()));
    }

    private static AuditEventEntity Event(string entityType, AuditAction action, string changes) => new()
    {
        At = TestData.Now,
        UserName = "Michael Munnis",
        EntityType = entityType,
        EntityId = entityType == AuditEntityTypes.KnowledgeEntry && action == AuditAction.Update ? EntryId.ToString() : Guid.CreateVersion7().ToString(),
        Action = action,
        Changes = changes,
    };

    /// <summary>Vendor (vendor name) before Certificates, as the record shows them.</summary>
    private static EffectiveLayout Layout() => EffectiveLayout.Build(
        new()
        {
            Sections =
            [
                new() { Key = "vendor", Title = "Vendor", Order = 40 },
                new() { Key = "certs", Title = "Certificates", Order = 50 },
            ],
            Fields =
            [
                new() { Key = "vendorName", Section = "vendor", Label = "Vendor name", Type = "text", Order = 10 },
                new() { Key = "certificates", Section = "certs", Label = "Certificates", Type = "list", Settings = new() { ["itemType"] = "certificate" }, Order = 10 },
            ],
        },
        new RecordDocument());
}
