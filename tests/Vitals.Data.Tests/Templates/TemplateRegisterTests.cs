using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Vitals.Core.Fields;
using Vitals.Core.Templates;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Templates;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Templates;

public sealed class TemplateRegisterTests : IDisposable
{
    private static readonly TemplateDefinitionValidator Validator = new(FieldTypeRegistry.CreateDefault());

    private readonly TestDatabase _database = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(TestData.Now));
    private readonly TestUser _user = new("Marcus Lee");

    public void Dispose() => _database.Dispose();

    private VitalsDbContext Context() => _database.CreateContext(new AuditInterceptor(_user, _clock));

    private TemplateService Service(VitalsDbContext db) => new(db, Validator, _clock, _user);

    /// <summary>A template with versions 1 to <paramref name="versions"/>, the last published by Sam Whitaker on June 12.</summary>
    private static async Task<TemplateEntity> AddTemplateAsync(VitalsDbContext db, string name, TemplateAppliesTo appliesTo = TemplateAppliesTo.System, int versions = 1)
    {
        var template = TestData.Template(name, appliesTo);
        template.CurrentVersion = versions;
        db.Add(template);
        for (var v = 1; v <= versions; v++)
        {
            var version = TestData.Version(template, v);
            version.CreatedAt = new DateTime(2026, 6, v + 9, 9, 0, 0, DateTimeKind.Utc);
            version.CreatedBy = v == versions ? "Sam Whitaker" : "System";
            db.Add(version);
        }

        await db.SaveChangesAsync();
        return template;
    }

    private static SystemRecord System(TemplateEntity template, string name, int version, string classCode = "A")
    {
        var system = TestData.System(template, name);
        system.TemplateVersion = version;
        system.ClassCode = classCode;
        system.OwnerName = "Ana Okafor";
        return system;
    }

    [Fact]
    public async Task The_register_lists_systems_templates_first_with_their_versions_and_records_by_version()
    {
        await using var db = Context();
        var vended = await AddTemplateAsync(db, "Vended System", versions: 3);
        var developed = await AddTemplateAsync(db, "Developed System");
        var feed = await AddTemplateAsync(db, "Interface", TemplateAppliesTo.Component);
        var harbor = System(vended, "Harbor HR", 3);
        var courtroom = System(vended, "Courtroom Recording", 2);
        var fleetwise = System(vended, "Fleetwise Maintenance", 2);
        var retired = System(vended, "PeopleTrack", 1);
        retired.IsArchived = true;
        var payroll = TestData.Component(harbor);
        payroll.TemplateId = feed.Id;
        payroll.TemplateVersion = 1;
        db.AddRange(harbor, courtroom, fleetwise, retired, payroll);
        await db.SaveChangesAsync();

        var register = await Service(db).RegisterAsync();

        Assert.Equal(["Developed System", "Vended System", "Interface"], register.Items.Select(t => t.Name));
        Assert.Equal((3, 0), (register.Active, register.Archived));
        var item = register.Items[1];
        Assert.Equal((vended.Id, TemplateAppliesTo.System, 3), (item.Id, item.AppliesTo, item.CurrentVersion));
        Assert.Equal((new DateTime(2026, 6, 12, 9, 0, 0, DateTimeKind.Utc), "Sam Whitaker"), (item.PublishedAt, item.PublishedBy));
        Assert.Equal([new VersionCount(3, 1), new VersionCount(2, 2)], item.Records);
        Assert.Equal((false, null, null), (item.IsArchived, item.ArchivedAt, item.ArchivedBy));
        Assert.Empty(register.Items[0].Records);
        Assert.Equal([new VersionCount(1, 1)], register.Items[2].Records);
        Assert.Equal(developed.Id, register.Items[0].Id);
    }

    [Fact]
    public async Task Archived_templates_join_the_register_on_request_with_who_archived_them_and_when()
    {
        await using (var db = Context())
        {
            await AddTemplateAsync(db, "Network Appliance");
            await AddTemplateAsync(db, "Vended System");
        }

        await using (var db = Context())
        {
            var appliance = await db.Templates.SingleAsync(t => t.Name == "Network Appliance");
            _clock.Advance(TimeSpan.FromDays(1));
            Assert.True((await Service(db).ArchiveAsync(appliance.Id)).IsOk);
        }

        await using var read = Context();
        var active = await Service(read).RegisterAsync();
        var all = await Service(read).RegisterAsync(includeArchived: true);

        Assert.Equal(["Vended System"], active.Items.Select(t => t.Name));
        Assert.Equal((1, 1), (active.Active, active.Archived));
        var archived = Assert.Single(all.Items, t => t.IsArchived);
        Assert.Equal(("Network Appliance", TestData.Now.AddDays(1), "Marcus Lee"), (archived.Name, archived.ArchivedAt, archived.ArchivedBy));
    }

    [Fact]
    public async Task Archiving_keeps_the_records_that_use_the_template_working()
    {
        await using var db = Context();
        var template = await AddTemplateAsync(db, "Integration", TemplateAppliesTo.System);
        var system = System(template, "Harbor HR", 1);
        db.Add(system);
        await db.SaveChangesAsync();

        var result = await Service(db).ArchiveAsync(template.Id);

        Assert.True(result.Value!.IsArchived);
        await using var read = Context();
        var kept = await read.Records.SingleAsync();
        Assert.Equal((false, template.Id, 1), (kept.IsArchived, kept.TemplateId, kept.TemplateVersion));
        Assert.Equal(1, await read.AuditEvents.CountAsync(e => e.EntityType == "Template" && e.Action == AuditAction.Archive));
    }

    [Fact]
    public async Task The_records_view_lists_the_active_records_oldest_version_first_then_by_name()
    {
        await using var db = Context();
        var vended = await AddTemplateAsync(db, "Vended System", versions: 3);
        var harbor = System(vended, "Harbor HR", 3);
        var fleetwise = System(vended, "Fleetwise Maintenance", 2, "C");
        fleetwise.OwnerName = "Rob Tanaka";
        fleetwise.UpdatedAt = new DateTime(2025, 9, 18, 10, 0, 0, DateTimeKind.Utc);
        fleetwise.UpdatedBy = "Rob Tanaka";
        var courtroom = System(vended, "Courtroom Recording", 2);
        var keystone = System(vended, "keystone Access", 3);
        var retired = System(vended, "PeopleTrack", 1);
        retired.IsArchived = true;
        db.AddRange(harbor, fleetwise, courtroom, keystone, retired);
        await db.SaveChangesAsync();

        var all = (await Service(db).RecordsAsync(vended.Id, null, 1, 25)).Value!;
        var older = (await Service(db).RecordsAsync(vended.Id, 3, 1, 25)).Value!;
        var second = (await Service(db).RecordsAsync(vended.Id, null, 2, 3)).Value!;

        Assert.Equal(["Courtroom Recording", "Fleetwise Maintenance", "Harbor HR", "keystone Access"], all.Items.Select(r => r.Name));
        Assert.Equal((4, 4, 2, 3), (all.Total, all.AllRecords, all.OnOlderVersions, all.CurrentVersion));
        Assert.Equal(["Courtroom Recording", "Fleetwise Maintenance"], older.Items.Select(r => r.Name));
        Assert.Equal((2, 4, 2), (older.Total, older.AllRecords, older.OnOlderVersions));
        Assert.Equal(["keystone Access"], second.Items.Select(r => r.Name));
        Assert.Equal((4, 2, 3), (second.Total, second.Page, second.PageSize));
        var row = older.Items[1];
        Assert.Equal(
            (fleetwise.Id, RecordKind.System, "C", "Rob Tanaka", 2, new DateTime(2025, 9, 18, 10, 0, 0, DateTimeKind.Utc), "Rob Tanaka", (OwningSystem?)null),
            (row.Id, row.Kind, row.ClassCode, row.OwnerName, row.TemplateVersion, row.UpdatedAt, row.UpdatedBy, row.System));
    }

    [Fact]
    public async Task A_component_is_listed_with_the_system_it_is_part_of()
    {
        await using var db = Context();
        var vended = await AddTemplateAsync(db, "Vended System");
        var feed = await AddTemplateAsync(db, "Interface", TemplateAppliesTo.Component, versions: 2);
        var harbor = System(vended, "Harbor HR", 1);
        var payroll = TestData.Component(harbor);
        payroll.TemplateId = feed.Id;
        payroll.TemplateVersion = 1;
        db.AddRange(harbor, payroll);
        await db.SaveChangesAsync();

        var row = Assert.Single((await Service(db).RecordsAsync(feed.Id, 2, 1, 25)).Value!.Items);

        Assert.Equal((RecordKind.Component, "Payroll export feed", null), (row.Kind, row.Name, row.ClassCode));
        Assert.Equal(new OwningSystem(harbor.Id, "Harbor HR", "A"), row.System);
    }

    [Fact]
    public async Task The_records_view_checks_its_paging_and_its_template()
    {
        await using var db = Context();
        var template = await AddTemplateAsync(db, "Vended System");

        var invalid = await Service(db).RecordsAsync(template.Id, 0, 0, 201);
        var missing = await Service(db).RecordsAsync(Guid.NewGuid(), null, 1, 25);

        Assert.Equal(["page", "pageSize", "olderThan"], invalid.Errors.Select(e => e.Path));
        Assert.Equal((OperationStatus.NotFound, "This template does not exist."), (missing.Status, missing.Message));
    }

    [Fact]
    public async Task A_name_and_description_change_at_once_and_stay_unique_among_active_templates()
    {
        await using var db = Context();
        var vended = await AddTemplateAsync(db, "Vended System");
        await AddTemplateAsync(db, "Interface", TemplateAppliesTo.Component);
        var archived = await AddTemplateAsync(db, "Network Appliance");
        archived.IsArchived = true;
        await db.SaveChangesAsync();

        var renamed = await Service(db).ChangeDetailsAsync(vended.Id, new TemplateDetailsChange("  Bought System ", " Bought from a vendor. "));
        var taken = await Service(db).ChangeDetailsAsync(vended.Id, new TemplateDetailsChange("interface", null));
        var archivedName = await Service(db).ChangeDetailsAsync(vended.Id, new TemplateDetailsChange("Network Appliance", null));
        var blank = await Service(db).ChangeDetailsAsync(vended.Id, new TemplateDetailsChange(" ", new string('x', 2001)));
        var itself = await Service(db).ChangeDetailsAsync(vended.Id, new TemplateDetailsChange("Network Appliance", null));

        Assert.Equal(("Bought System", "Bought from a vendor."), (renamed.Value!.Name, renamed.Value.Description));
        Assert.Equal(new FieldError("name", "An active template is already called Interface. Choose another name."), Assert.Single(taken.Errors));
        Assert.True(archivedName.IsOk);
        Assert.Equal(["name", "description"], blank.Errors.Select(e => e.Path));
        Assert.Equal(("Network Appliance", null), (itself.Value!.Name, itself.Value.Description));
        await using var read = Context();
        Assert.Equal(1, (await read.Templates.SingleAsync(t => t.Id == vended.Id)).CurrentVersion);
        Assert.Equal(2, await read.AuditEvents.CountAsync(e => e.EntityType == "Template" && e.EntityId == vended.Id.ToString() && e.Action == AuditAction.Update));
    }

    [Fact]
    public async Task An_archived_template_keeps_its_name_and_description_until_it_is_restored()
    {
        await using var db = Context();
        var template = await AddTemplateAsync(db, "Network Appliance");
        await Service(db).ArchiveAsync(template.Id);

        var result = await Service(db).ChangeDetailsAsync(template.Id, new TemplateDetailsChange("Appliance", null));
        var missing = await Service(db).ChangeDetailsAsync(Guid.NewGuid(), new TemplateDetailsChange("Appliance", null));

        Assert.Equal((OperationStatus.Conflict, "This template is archived. Restore it before changing it."), (result.Status, result.Message));
        Assert.Equal(OperationStatus.NotFound, missing.Status);
    }

    [Fact]
    public async Task Restoring_offers_a_template_again_unless_an_active_one_has_its_name()
    {
        await using (var db = Context())
        {
            var appliance = await AddTemplateAsync(db, "Network Appliance");
            var cloud = await AddTemplateAsync(db, "Cloud Service");
            await Service(db).ArchiveAsync(appliance.Id);
            await Service(db).ArchiveAsync(cloud.Id);
            await AddTemplateAsync(db, "cloud service");
        }

        await using var write = Context();
        var appliance2 = await write.Templates.SingleAsync(t => t.Name == "Network Appliance");
        var cloud2 = await write.Templates.SingleAsync(t => t.Name == "Cloud Service");
        var restored = await Service(write).RestoreAsync(appliance2.Id);
        var again = await Service(write).RestoreAsync(appliance2.Id);
        var taken = await Service(write).RestoreAsync(cloud2.Id);

        Assert.False(restored.Value!.IsArchived);
        Assert.True(again.IsOk);
        Assert.Equal((OperationStatus.Conflict, "An active template is already called cloud service. Rename it first, then restore this one."), (taken.Status, taken.Message));
        await using var read = Context();
        Assert.Equal(1, await read.AuditEvents.CountAsync(e => e.EntityType == "Template" && e.Action == AuditAction.Restore));
        Assert.True((await read.Templates.SingleAsync(t => t.Id == cloud2.Id)).IsArchived);
    }
}
