using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Records;

public sealed class RecordServiceReadTests : RecordTestBase
{
    private async Task ArchiveDirectlyAsync(Guid id, Guid? batch = null)
    {
        await using var db = Database.CreateContext();
        var record = await db.Records.SingleAsync(r => r.Id == id);
        record.IsArchived = true;
        record.ArchiveBatchId = batch ?? Guid.NewGuid();
        await db.SaveChangesAsync();
    }

    private async Task<RecordDetails> GetAsync(Guid id)
    {
        await using var db = Database.CreateContext();
        var result = await Records(db).GetAsync(id);
        Assert.True(result.IsOk, Describe(result));
        return result.Value!;
    }

    private async Task<PagedResult<SystemSummary>> ListAsync(SystemListQuery query)
    {
        await using var db = Database.CreateContext();
        var result = await Records(db).ListSystemsAsync(query);
        Assert.True(result.IsOk, Describe(result));
        return result.Value!;
    }

    [Fact]
    public async Task A_systems_details_hold_its_component_tree_without_archived_components()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id, ComponentInput("Payroll export feed") with { Placement = new ComponentPlacement(null, 2) });
        await CreateComponentAsync(system.Id, ComponentInput("Nightly roster sync") with { Placement = new ComponentPlacement(null, 1) });
        await CreateComponentAsync(system.Id, ComponentInput("Roster file", feed.Id));
        var retired = await CreateComponentAsync(system.Id, ComponentInput("Old feed"));
        await ArchiveDirectlyAsync(retired.Id);

        var details = await GetAsync(system.Id);

        Assert.Equal(["Nightly roster sync", "Payroll export feed"], details.Components.Select(c => c.Name));
        Assert.Empty(details.Components[0].Children);
        Assert.Equal("Roster file", Assert.Single(details.Components[1].Children).Name);
    }

    [Fact]
    public async Task An_archived_systems_details_hold_the_components_archived_with_it()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id, ComponentInput(valuesJson: """
            { "secrets": [ { "name": "svc_harbor_sftp", "expiresOn": "2026-11-15" } ] }
            """));
        var retired = await CreateComponentAsync(system.Id, ComponentInput("Old feed", valuesJson: """
            { "secrets": [ { "name": "svc_old_feed", "expiresOn": "2026-10-20" } ] }
            """));
        var batch = Guid.NewGuid();
        await ArchiveDirectlyAsync(retired.Id);
        await ArchiveDirectlyAsync(feed.Id, batch);
        await ArchiveDirectlyAsync(system.Id, batch);

        var details = await GetAsync(system.Id);

        Assert.Equal(["Payroll export feed"], details.Components.Select(c => c.Name));
        Assert.Equal(["svc_harbor_sftp"], details.Expiring.Select(e => e.Name));
    }

    [Fact]
    public async Task A_components_details_hold_its_sub_components_and_name_its_system()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        await CreateComponentAsync(system.Id, ComponentInput("Roster file", feed.Id));

        var details = await GetAsync(feed.Id);

        Assert.Equal("Harbor HR", details.SystemName);
        Assert.Equal("Roster file", Assert.Single(details.Components).Name);
    }

    [Fact]
    public async Task The_system_rollup_lists_every_watched_date_under_it_soonest_first()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: """
            { "certificates": [ { "subject": "harbor.riverton.gov", "expiresOn": "2026-12-01" } ] }
            """));
        var feed = await CreateComponentAsync(system.Id, ComponentInput(valuesJson: """
            { "secrets": [ { "name": "svc_harbor_sftp", "expiresOn": "2026-11-15" } ] }
            """));
        var retired = await CreateComponentAsync(system.Id, ComponentInput("Old feed", valuesJson: """
            { "secrets": [ { "name": "svc_old_feed", "expiresOn": "2026-10-20" } ] }
            """));
        await ArchiveDirectlyAsync(retired.Id);

        var expiring = (await GetAsync(system.Id)).Expiring;

        Assert.Equal(
            [
                (feed.Id, "Payroll export feed", WatchKind.Secret, "svc_harbor_sftp", new DateOnly(2026, 11, 15)),
                (system.Id, "Harbor HR", WatchKind.Certificate, "harbor.riverton.gov", new DateOnly(2026, 12, 1)),
            ],
            expiring.Select(e => (e.RecordId, e.RecordName, e.Kind, e.Name, e.ExpiresOn)));
        Assert.Equal("svc_harbor_sftp", Assert.Single((await GetAsync(feed.Id)).Expiring).Name);
    }

    [Fact]
    public async Task The_details_count_knowledge_entries_with_and_without_components()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        await using (var db = Database.CreateContext())
        {
            foreach (var (recordId, number) in new[] { (system.Id, 8L), (system.Id, 12L), (feed.Id, 31L) })
            {
                db.KnowledgeEntries.Add(new KnowledgeEntryEntity
                {
                    Number = number,
                    RecordId = recordId,
                    Title = $"Entry {number}",
                    Solution = "<p>Fixed.</p>",
                    CreatedAt = TestData.Now,
                    CreatedBy = "Test",
                    UpdatedAt = TestData.Now,
                    UpdatedBy = "Test",
                });
            }

            await db.SaveChangesAsync();
        }

        var systemDetails = await GetAsync(system.Id);
        var feedDetails = await GetAsync(feed.Id);
        Assert.Equal((2, 3), (systemDetails.KnowledgeEntryCount, systemDetails.KnowledgeEntryCountWithComponents));
        Assert.Equal((1, 1), (feedDetails.KnowledgeEntryCount, feedDetails.KnowledgeEntryCountWithComponents));
    }

    [Fact]
    public async Task Getting_a_missing_record_or_one_of_the_other_kind_is_not_found()
    {
        var system = await CreateSystemAsync();

        await using var db = Database.CreateContext();
        var missing = await Records(db).GetAsync(Guid.NewGuid());
        var wrongKind = await Records(db).GetAsync(system.Id, RecordKind.Component);

        Assert.Equal((OperationStatus.NotFound, "This system or component does not exist."), (missing.Status, missing.Message));
        Assert.Equal((OperationStatus.NotFound, "This component does not exist."), (wrongKind.Status, wrongKind.Message));
    }

    [Fact]
    public async Task Systems_are_listed_by_name_one_page_at_a_time()
    {
        foreach (var name in new[] { "Permit Portal", "harbor HR", "Keystone Access" })
        {
            await CreateSystemAsync(SystemInput(name));
        }

        var first = await ListAsync(new SystemListQuery(Page: 1, PageSize: 2));
        var second = await ListAsync(new SystemListQuery(Page: 2, PageSize: 2));

        Assert.Equal((3, 1, 2), (first.Total, first.Page, first.PageSize));
        Assert.Equal(["harbor HR", "Keystone Access"], first.Items.Select(s => s.Name));
        Assert.Equal(["Permit Portal"], second.Items.Select(s => s.Name));
        Assert.Equal("Vended System", first.Items[0].TemplateName);
    }

    [Fact]
    public async Task Systems_can_be_filtered_by_type_class_owner_and_template()
    {
        Guid otherTemplate;
        await using (var db = Database.CreateContext())
        {
            otherTemplate = await AddTemplateAsync(db, "Developed System", TemplateAppliesTo.System, "{}");
        }

        await CreateSystemAsync(SystemInput("Harbor HR") with { OwnerName = "Dana Wells", OwnerEmail = "dana.wells@riverton.gov" });
        await CreateSystemAsync(SystemInput("Permit Portal", classCode: "B") with { TypeCode = "Developed", TemplateId = otherTemplate });
        await CreateSystemAsync(SystemInput("Keystone Access") with { OwnerEmail = "it-security@riverton.gov" });

        Assert.Equal(["Permit Portal"], (await ListAsync(new SystemListQuery(TypeCode: "developed"))).Items.Select(s => s.Name));
        Assert.Equal(["Permit Portal"], (await ListAsync(new SystemListQuery(ClassCode: "b"))).Items.Select(s => s.Name));
        Assert.Equal(["Harbor HR"], (await ListAsync(new SystemListQuery(Owner: "WELLS"))).Items.Select(s => s.Name));
        Assert.Equal(["Keystone Access"], (await ListAsync(new SystemListQuery(Owner: "security@"))).Items.Select(s => s.Name));
        Assert.Equal(["Permit Portal"], (await ListAsync(new SystemListQuery(TemplateId: otherTemplate))).Items.Select(s => s.Name));
    }

    [Fact]
    public async Task The_name_filter_matches_part_of_a_name_or_an_alias_ignoring_case()
    {
        await CreateSystemAsync(SystemInput("Harbor HR") with { Aliases = ["HRIS", "the HR system"] });
        await CreateSystemAsync(SystemInput("Permit Portal") with { Aliases = ["ePermits"] });
        await CreateSystemAsync(SystemInput("Keystone Access") with { Aliases = ["Badges"] });

        Assert.Equal(["Harbor HR"], (await ListAsync(new SystemListQuery(Q: "hris"))).Items.Select(s => s.Name));
        Assert.Equal(["Permit Portal"], (await ListAsync(new SystemListQuery(Q: "PERMIT"))).Items.Select(s => s.Name));
        Assert.Equal(["Harbor HR"], (await ListAsync(new SystemListQuery(Q: "  harbor h  "))).Items.Select(s => s.Name));
        Assert.Equal(["Harbor HR", "Keystone Access", "Permit Portal"], (await ListAsync(new SystemListQuery(Q: "S"))).Items.Select(s => s.Name));
        Assert.Equal(["Keystone Access"], (await ListAsync(new SystemListQuery(Q: "badge"))).Items.Select(s => s.Name));
        Assert.Empty((await ListAsync(new SystemListQuery(Q: "payroll"))).Items);
        Assert.Equal(3, (await ListAsync(new SystemListQuery(Q: "   "))).Total);
    }

    [Fact]
    public async Task Listed_systems_carry_their_aliases()
    {
        await CreateSystemAsync(SystemInput("Harbor HR") with { Aliases = ["HRIS", "Harbor", "the HR system"] });
        await CreateSystemAsync(SystemInput("Keystone Access"));

        var page = await ListAsync(new SystemListQuery());

        Assert.Equal(["HRIS", "Harbor", "the HR system"], page.Items[0].Aliases);
        Assert.Empty(page.Items[1].Aliases);
    }

    [Fact]
    public async Task A_name_filter_longer_than_the_limit_is_invalid()
    {
        await using var db = Database.CreateContext();

        var result = await Records(db).ListSystemsAsync(new SystemListQuery(Q: new string('a', RecordService.MaxQueryLength + 1)));
        var trimmed = await Records(db).ListSystemsAsync(new SystemListQuery(Q: $"  {new string('a', RecordService.MaxQueryLength)}  "));

        Assert.Equal([new FieldError("q", "Use at most 100 characters.")], result.Errors);
        Assert.True(trimmed.IsOk);
    }

    [Fact]
    public async Task Archived_systems_are_listed_only_when_asked_for()
    {
        await CreateSystemAsync();
        var retired = await CreateSystemAsync(SystemInput("Permit Portal"));
        await ArchiveDirectlyAsync(retired.Id);

        Assert.Equal(["Harbor HR"], (await ListAsync(new SystemListQuery())).Items.Select(s => s.Name));
        Assert.Equal(["Permit Portal"], (await ListAsync(new SystemListQuery(Archived: true))).Items.Select(s => s.Name));
    }

    [Fact]
    public async Task Listed_systems_count_certificates_and_secrets_that_expire_within_30_days_with_their_components()
    {
        // Today is 2026-10-03, so the window ends on 2026-11-02. The renewal date is watched too, but it is not a
        // certificate or a secret; the archived component's secret no longer counts.
        var system = await CreateSystemAsync(SystemInput("Harbor HR", """
            {
              "renewalDate": "2026-10-10",
              "certificates": [
                { "subject": "harbor.riverton.example", "expiresOn": "2026-11-02" },
                { "subject": "harbor-int.riverton.example", "expiresOn": "2026-11-03" }
              ]
            }
            """));
        await CreateComponentAsync(system.Id, ComponentInput(valuesJson: """
            { "secrets": [ { "name": "svc_harbor_sftp", "expiresOn": "2026-09-30" } ] }
            """));
        var retired = await CreateComponentAsync(system.Id, ComponentInput("Old feed", valuesJson: """
            { "secrets": [ { "name": "svc_old_feed", "expiresOn": "2026-09-01" } ] }
            """));
        await ArchiveDirectlyAsync(retired.Id);
        await CreateSystemAsync(SystemInput("Keystone Access"));

        var page = await ListAsync(new SystemListQuery());

        Assert.Equal((2, new DateOnly(2026, 9, 30)), (page.Items[0].ExpiringSoon, page.Items[0].SoonestExpiry));
        Assert.Equal((0, (DateOnly?)null), (page.Items[1].ExpiringSoon, page.Items[1].SoonestExpiry));
    }

    [Fact]
    public async Task An_archived_system_counts_its_own_items_and_those_of_the_components_archived_with_it()
    {
        var system = await CreateSystemAsync(SystemInput("PeopleTrack", """
            { "certificates": [ { "subject": "peopletrack.riverton.example", "expiresOn": "2026-10-20" } ] }
            """));
        var feed = await CreateComponentAsync(system.Id, ComponentInput(valuesJson: """
            { "secrets": [ { "name": "svc_peopletrack", "expiresOn": "2026-10-04" } ] }
            """));
        var earlier = await CreateComponentAsync(system.Id, ComponentInput("Old feed", valuesJson: """
            { "secrets": [ { "name": "svc_old_feed", "expiresOn": "2026-09-01" } ] }
            """));
        var batch = Guid.NewGuid();
        await ArchiveDirectlyAsync(earlier.Id);
        await ArchiveDirectlyAsync(feed.Id, batch);
        await ArchiveDirectlyAsync(system.Id, batch);

        var item = Assert.Single((await ListAsync(new SystemListQuery(Archived: true))).Items);

        Assert.Equal((2, new DateOnly(2026, 10, 4)), (item.ExpiringSoon, item.SoonestExpiry));
    }

    [Fact]
    public async Task Paging_outside_the_limits_is_invalid()
    {
        await using var db = Database.CreateContext();

        var result = await Records(db).ListSystemsAsync(new SystemListQuery(Page: 0, PageSize: 201));

        Assert.Equal(
            [new FieldError("page", "Use a page number of 1 or more."), new FieldError("pageSize", "Use a page size from 1 to 200.")],
            result.Errors);
    }

    [Fact]
    public async Task The_component_tree_includes_archived_components_only_when_asked_for()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var file = await CreateComponentAsync(system.Id, ComponentInput("Roster file", feed.Id));
        await ArchiveDirectlyAsync(file.Id);

        await using var db = Database.CreateContext();
        var active = (await Records(db).ListComponentsAsync(system.Id)).Value!;
        var all = (await Records(db).ListComponentsAsync(system.Id, includeArchived: true)).Value!;
        var missing = await Records(db).ListComponentsAsync(Guid.NewGuid());

        Assert.Empty(Assert.Single(active).Children);
        Assert.True(Assert.Single(Assert.Single(all).Children).IsArchived);
        Assert.Equal((OperationStatus.NotFound, "This system does not exist."), (missing.Status, missing.Message));
    }

    [Fact]
    public async Task A_page_number_far_beyond_the_data_is_an_empty_page()
    {
        await CreateSystemAsync();

        var page = await ListAsync(new SystemListQuery(Page: int.MaxValue, PageSize: RecordService.MaxPageSize));

        Assert.Empty(page.Items);
        Assert.Equal(1, page.Total);
    }

    [Fact]
    public async Task A_component_whose_parent_is_not_listed_is_shown_at_the_top_level()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id);
        var roster = await CreateComponentAsync(system.Id, ComponentInput("Roster file", feed.Id));
        await using (var db = Database.CreateContext())
        {
            // What an accepted race leaves behind: the parent is archived alone while the sub-component stays active.
            (await db.Records.SingleAsync(r => r.Id == feed.Id)).IsArchived = true;
            await db.SaveChangesAsync();
        }

        await using var read = Database.CreateContext();
        var tree = (await Records(read).ListComponentsAsync(system.Id)).Value!;

        var node = Assert.Single(tree);
        Assert.Equal(roster.Id, node.Id);
    }
}
