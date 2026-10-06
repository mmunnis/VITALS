using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Links;
using Vitals.Data.Lookups;
using Vitals.Data.Records;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Links;

public sealed class LinkServiceTests : RecordTestBase
{
    private async Task<OperationResult<RecordLinkView>> LinkAsync(Guid fromId, Guid toId, string? linkType = "depends-on", string? note = null)
    {
        await using var db = Database.CreateContext();
        return await new LinkService(db).CreateAsync(fromId, new LinkInput(toId, linkType, note));
    }

    private async Task<IReadOnlyList<RecordLinkView>> ListAsync(Guid recordId, bool includeComponents = false)
    {
        await using var db = Database.CreateContext();
        var result = await new LinkService(db).ListForRecordAsync(recordId, includeComponents);
        Assert.True(result.IsOk, Describe(result));
        return result.Value!;
    }

    [Fact]
    public async Task A_link_shows_on_both_records_with_the_label_for_each_side()
    {
        var harbor = await CreateSystemAsync();
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));

        var created = await LinkAsync(harbor.Id, erp.Id, " DEPENDS-ON ", " Payroll totals. ");

        Assert.True(created.IsOk, Describe(created));
        Assert.Equal(
            (LinkDirection.Outgoing, erp.Id, "Riverton ERP", "depends-on", "Depends on", "Payroll totals."),
            (created.Value.Direction, created.Value.OtherRecordId, created.Value.OtherRecordName, created.Value.LinkTypeCode, created.Value.Label, created.Value.Note));
        Assert.Equal((LinkDirection.Outgoing, "Riverton ERP", "Depends on"), Single(await ListAsync(harbor.Id)));
        Assert.Equal((LinkDirection.Incoming, "Harbor HR", "Required by"), Single(await ListAsync(erp.Id)));

        await using var db = Database.CreateContext();
        Assert.Equal("depends-on", (await db.RecordLinks.SingleAsync()).LinkTypeCode);
        var edit = await Records(db).UpdateAsync(harbor.Id, Edit(harbor));
        Assert.True(edit.IsOk, "a link never changes the record's stamp");

        static (LinkDirection, string, string) Single(IReadOnlyList<RecordLinkView> links)
        {
            var link = Assert.Single(links);
            return (link.Direction, link.OtherRecordName, link.Label);
        }
    }

    [Fact]
    public async Task A_link_says_which_record_it_is_on_and_where_the_other_record_sits()
    {
        var harbor = await CreateSystemAsync();
        var cluster = await CreateSystemAsync(SystemInput("SQLCLUS01", classCode: "B"));
        var payroll = await CreateComponentAsync(cluster.Id, ComponentInput("Payroll database"));
        await LinkAsync(harbor.Id, payroll.Id);

        var outgoing = Assert.Single(await ListAsync(harbor.Id));
        var incoming = Assert.Single(await ListAsync(payroll.Id));

        Assert.Equal(
            (harbor.Id, payroll.Id, (Guid?)cluster.Id, "SQLCLUS01", "B", ComponentTemplateId),
            (outgoing.RecordId, outgoing.OtherRecordId, outgoing.OtherRecordSystemId, outgoing.OtherRecordSystemName, outgoing.OtherRecordClassCode, outgoing.OtherRecordTemplateId));
        Assert.Equal(
            (payroll.Id, harbor.Id, (Guid?)null, (string?)null, "A", SystemTemplateId),
            (incoming.RecordId, incoming.OtherRecordId, incoming.OtherRecordSystemId, incoming.OtherRecordSystemName, incoming.OtherRecordClassCode, incoming.OtherRecordTemplateId));
    }

    [Fact]
    public async Task A_system_lists_its_components_links_too_when_asked()
    {
        var cluster = await CreateSystemAsync(SystemInput("SQLCLUS01"));
        var payroll = await CreateComponentAsync(cluster.Id, ComponentInput("Payroll database"));
        var permits = await CreateComponentAsync(cluster.Id, ComponentInput("Permits database"));
        var archived = await CreateComponentAsync(cluster.Id, ComponentInput("Old database"));
        var harbor = await CreateSystemAsync();
        var portal = await CreateSystemAsync(SystemInput("Permit Portal"));
        var directory = await CreateSystemAsync(SystemInput("Active Directory"));
        await LinkAsync(cluster.Id, directory.Id);
        await LinkAsync(harbor.Id, payroll.Id);
        await LinkAsync(portal.Id, permits.Id);
        await LinkAsync(harbor.Id, archived.Id);
        await using (var db = Context())
        {
            Assert.True((await Records(db).ArchiveAsync(archived.Id)).IsOk);
        }

        var all = await ListAsync(cluster.Id, includeComponents: true);

        Assert.Equal(
            [(cluster.Id, "Depends on", "Active Directory"), (payroll.Id, "Required by", "Harbor HR"), (permits.Id, "Required by", "Permit Portal")],
            all.Select(l => (l.RecordId, l.Label, l.OtherRecordName)));
        Assert.Single(await ListAsync(cluster.Id));
    }

    [Fact]
    public async Task Links_are_listed_outgoing_first_then_by_label()
    {
        var harbor = await CreateSystemAsync();
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));
        var directory = await CreateSystemAsync(SystemInput("Active Directory"));
        var peopleTrack = await CreateSystemAsync(SystemInput("PeopleTrack"));
        await LinkAsync(harbor.Id, peopleTrack.Id, "replaced-by");
        await LinkAsync(directory.Id, harbor.Id, "integrates-with");
        await LinkAsync(harbor.Id, erp.Id);

        var links = await ListAsync(harbor.Id);

        Assert.Equal(
            [
                (LinkDirection.Outgoing, "Depends on", "Riverton ERP"),
                (LinkDirection.Outgoing, "Replaced by", "PeopleTrack"),
                (LinkDirection.Incoming, "Integrates with", "Active Directory"),
            ],
            links.Select(l => (l.Direction, l.Label, l.OtherRecordName)));
    }

    [Fact]
    public async Task A_record_cannot_link_to_itself_or_to_a_missing_record()
    {
        var harbor = await CreateSystemAsync();

        var self = await LinkAsync(harbor.Id, harbor.Id);
        var missing = await LinkAsync(harbor.Id, Guid.NewGuid());
        var fromMissing = await LinkAsync(Guid.NewGuid(), harbor.Id);

        Assert.Equal(new FieldError("toRecordId", "A record can't link to itself."), Assert.Single(self.Errors));
        Assert.Equal(new FieldError("toRecordId", "Choose a system or component."), Assert.Single(missing.Errors));
        Assert.Equal((OperationStatus.NotFound, "This system or component does not exist."), (fromMissing.Status, fromMissing.Message));
    }

    [Fact]
    public async Task The_link_type_must_be_an_active_link_type_and_the_note_fit()
    {
        var harbor = await CreateSystemAsync();
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));
        await using (var db = Database.CreateContext())
        {
            (await db.LookupValues.SingleAsync(l => l.Code == "replaced-by")).IsActive = false;
            await db.SaveChangesAsync();
        }

        var blank = await LinkAsync(harbor.Id, erp.Id, " ");
        var unknown = await LinkAsync(harbor.Id, erp.Id, "blocks");
        var inactive = await LinkAsync(harbor.Id, erp.Id, "replaced-by", new string('n', 4001));

        Assert.Equal(new FieldError("linkTypeCode", "Choose a link type."), Assert.Single(blank.Errors));
        Assert.Equal(new FieldError("linkTypeCode", "blocks is not a link type."), Assert.Single(unknown.Errors));
        Assert.Equal(
            [
                new FieldError("linkTypeCode", "Replaced by is no longer offered. Choose another link type."),
                new FieldError("note", "Use at most 4000 characters."),
            ],
            inactive.Errors);
    }

    [Fact]
    public async Task A_duplicate_link_is_a_conflict_but_another_type_or_the_other_direction_is_fine()
    {
        var harbor = await CreateSystemAsync();
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));
        await LinkAsync(harbor.Id, erp.Id);

        var duplicate = await LinkAsync(harbor.Id, erp.Id, "Depends-On");
        var otherType = await LinkAsync(harbor.Id, erp.Id, "integrates-with");
        var otherDirection = await LinkAsync(erp.Id, harbor.Id);

        Assert.Equal((OperationStatus.Conflict, "Harbor HR is already linked to Riverton ERP as \"Depends on\"."), (duplicate.Status, duplicate.Message));
        Assert.True(otherType.IsOk);
        Assert.True(otherDirection.IsOk);
    }

    [Fact]
    public async Task A_duplicate_saved_by_a_rival_at_the_same_moment_is_a_conflict()
    {
        var harbor = await CreateSystemAsync();
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));
        var rival = new BeforeFirstSave(async () => Assert.True((await LinkAsync(harbor.Id, erp.Id)).IsOk));

        await using (var db = Database.CreateContext(rival))
        {
            var result = await new LinkService(db).CreateAsync(harbor.Id, new LinkInput(erp.Id, "depends-on"));

            Assert.Equal(OperationStatus.Conflict, result.Status);
        }

        Assert.Single(await ListAsync(harbor.Id));
    }

    [Fact]
    public async Task Deleting_a_link_removes_it_from_both_records()
    {
        var harbor = await CreateSystemAsync();
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));
        var link = (await LinkAsync(harbor.Id, erp.Id)).Value!;

        await using (var db = Database.CreateContext())
        {
            Assert.Equal(link.Id, (await new LinkService(db).DeleteAsync(link.Id)).Value);
            Assert.Equal(OperationStatus.NotFound, (await new LinkService(db).DeleteAsync(link.Id)).Status);
        }

        Assert.Empty(await ListAsync(harbor.Id));
        Assert.Empty(await ListAsync(erp.Id));
    }

    [Fact]
    public async Task An_active_record_may_link_to_and_unlink_from_an_archived_one()
    {
        var harbor = await CreateSystemAsync();
        var peopleTrack = await CreateSystemAsync(SystemInput("PeopleTrack"));
        var permit = await CreateSystemAsync(SystemInput("Permit Portal"));
        await using (var db = Database.CreateContext())
        {
            Assert.True((await Records(db).ArchiveAsync(peopleTrack.Id)).IsOk);
            Assert.True((await Records(db).ArchiveAsync(permit.Id)).IsOk);
        }

        var toArchived = await LinkAsync(harbor.Id, peopleTrack.Id, "replaced-by");
        var fromArchived = await LinkAsync(permit.Id, harbor.Id);
        OperationResult<Guid> unlink;
        await using (var db = Database.CreateContext())
        {
            unlink = await new LinkService(db).DeleteAsync(fromArchived.Value!.Id);
        }

        Assert.True(toArchived.IsOk, Describe(toArchived));
        Assert.True(unlink.IsOk, Describe(unlink));
        var link = Assert.Single(await ListAsync(harbor.Id));
        Assert.Equal(("PeopleTrack", true, "Replaced by"), (link.OtherRecordName, link.OtherRecordIsArchived, link.Label));
    }

    [Fact]
    public async Task Links_between_two_archived_records_cannot_change_but_are_still_listed()
    {
        var harbor = await CreateSystemAsync();
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));
        var directory = await CreateSystemAsync(SystemInput("Active Directory"));
        var link = (await LinkAsync(harbor.Id, erp.Id)).Value!;
        await using (var db = Database.CreateContext())
        {
            foreach (var id in new[] { harbor.Id, erp.Id, directory.Id })
            {
                Assert.True((await Records(db).ArchiveAsync(id)).IsOk);
            }
        }

        var add = await LinkAsync(harbor.Id, directory.Id);
        OperationResult<Guid> delete;
        await using (var db = Database.CreateContext())
        {
            delete = await new LinkService(db).DeleteAsync(link.Id);
        }

        Assert.Equal((OperationStatus.Conflict, "Both records are archived. Restore one of them before changing their links."), (add.Status, add.Message));
        Assert.Equal(OperationStatus.Conflict, delete.Status);
        var fromErp = Assert.Single(await ListAsync(erp.Id));
        Assert.Equal(("Harbor HR", true, RecordKind.System), (fromErp.OtherRecordName, fromErp.OtherRecordIsArchived, fromErp.OtherRecordKind));
    }

    [Fact]
    public async Task An_incoming_link_of_a_type_without_an_inverse_label_shows_the_label()
    {
        var harbor = await CreateSystemAsync();
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));
        await LinkAsync(harbor.Id, erp.Id);
        await using (var db = Database.CreateContext())
        {
            (await db.LookupValues.SingleAsync(l => l.Code == "depends-on")).InverseLabel = null;
            await db.SaveChangesAsync();
        }

        Assert.Equal("Depends on", Assert.Single(await ListAsync(erp.Id)).Label);
    }

    [Fact]
    public async Task A_link_of_an_unknown_type_shows_the_type_code()
    {
        var harbor = await CreateSystemAsync();
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));
        await using (var db = Database.CreateContext())
        {
            db.RecordLinks.Add(new RecordLinkEntity { FromRecordId = harbor.Id, ToRecordId = erp.Id, LinkTypeCode = "retired-type" });
            await db.SaveChangesAsync();
        }

        Assert.Equal("retired-type", Assert.Single(await ListAsync(harbor.Id)).Label);
        Assert.Equal("retired-type", Assert.Single(await ListAsync(erp.Id)).Label);
    }

    [Fact]
    public async Task A_deactivated_link_type_keeps_its_label_in_lists()
    {
        var harbor = await CreateSystemAsync();
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));
        await LinkAsync(harbor.Id, erp.Id);
        await using (var db = Database.CreateContext())
        {
            (await db.LookupValues.SingleAsync(l => l.Code == "depends-on")).IsActive = false;
            await db.SaveChangesAsync();
        }

        Assert.Equal("Depends on", Assert.Single(await ListAsync(harbor.Id)).Label);
        Assert.Equal("Required by", Assert.Single(await ListAsync(erp.Id)).Label);
    }

    [Fact]
    public void Two_link_types_whose_codes_differ_only_by_case_do_not_throw_and_the_first_wins()
    {
        var types = LinkService.ByCode(
        [
            TestData.Lookup(LookupCategories.LinkType, "depends-on", 10, label: "Depends on"),
            TestData.Lookup(LookupCategories.LinkType, "Depends-On", 20, label: "Depends on (old)"),
        ]);

        Assert.Equal("Depends on", types["DEPENDS-ON"].Label);
    }
}
