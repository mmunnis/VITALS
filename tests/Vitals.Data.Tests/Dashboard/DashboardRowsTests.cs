using Microsoft.EntityFrameworkCore;
using Vitals.Data.Entities;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Dashboard;

/// <summary>The dashboard's projections (sub-project 5 spec 3 "5a"): rebuilt on every save, like ExpiryWatches.</summary>
public sealed class DashboardRowsTests : RecordTestBase
{
    private const string Contacts = """
        {"vendorName":"Northwind","supportContacts":[
          {"name":"Dana Whitfield","email":"Dana.Whitfield@Riverton.example","isInternal":true},
          {"name":"Northwind Support Desk","directoryUrl":"https://support.northwind.example","isInternal":false},
          {"name":"HRIS Team","email":"hris@riverton.example","isInternal":true}
        ]}
        """;

    [Fact]
    public async Task A_save_records_the_owner_and_the_support_contacts_in_order()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: Contacts) with { OwnerName = "Dana Whitfield", OwnerEmail = "Dana.Whitfield@Riverton.example" });

        Assert.Equal(
            [
                (system.Id, RecordContactRole.Owner, "Dana Whitfield", "dana.whitfield@riverton.example", 0),
                (system.Id, RecordContactRole.Internal, "Dana Whitfield", "dana.whitfield@riverton.example", 1),
                (system.Id, RecordContactRole.External, "Northwind Support Desk", null, 2),
                (system.Id, RecordContactRole.Internal, "HRIS Team", "hris@riverton.example", 3),
            ],
            (await ContactsAsync(system.Id)).Select(c => (c.SystemId, c.Role, c.Name, c.Email, c.Position)));
    }

    [Fact]
    public async Task Saving_again_replaces_them()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: Contacts) with { OwnerName = "Dana Whitfield", OwnerEmail = "dana.whitfield@riverton.example" });
        await using var db = Context();

        var result = await Records(db).UpdateAsync(system.Id, Edit(system) with
        {
            OwnerName = null,
            OwnerEmail = null,
            Document = Doc("""{"vendorName":"Northwind","supportContacts":[{"name":"Priya Raman","email":"PRIYA.RAMAN@riverton.example","isInternal":true}]}"""),
        });

        Assert.True(result.IsOk, Describe(result));
        Assert.Equal(
            [(RecordContactRole.Internal, "Priya Raman", "priya.raman@riverton.example", 1)],
            (await ContactsAsync(system.Id)).Select(c => (c.Role, c.Name, c.Email, c.Position)));
    }

    [Fact]
    public async Task A_components_rows_name_its_system()
    {
        var system = await CreateSystemAsync();
        var feed = await CreateComponentAsync(system.Id, ComponentInput() with
        {
            OwnerEmail = "nadia.kerr@riverton.example",
            Document = Doc("""{"supportContacts":[{"name":"DBA Team","email":"dba@riverton.example","isInternal":true}]}"""),
        });

        Assert.Equal(
            [(feed.Id, system.Id, RecordContactRole.Owner, "nadia.kerr@riverton.example"), (feed.Id, system.Id, RecordContactRole.Internal, "dba@riverton.example")],
            (await ContactsAsync(feed.Id)).Select(c => (c.RecordId, c.SystemId, c.Role, c.Email)));
    }

    [Fact]
    public async Task Required_fields_left_empty_are_recorded_with_their_labels_until_they_are_filled()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: "{}"));
        var empty = await MissingAsync(system.Id);
        await using var db = Context();

        var result = await Records(db).UpdateAsync(system.Id, Edit(system) with { Document = Doc("""{"vendorName":"Northwind"}""") });

        Assert.True(result.IsOk, Describe(result));
        Assert.Equal([(system.Id, "vendorName", "Vendor name", 0)], empty.Select(m => (m.SystemId, m.FieldKey, m.Label, m.Position)));
        Assert.Equal(system.MissingRequired, empty.Select(m => m.FieldKey));
        Assert.Empty(await MissingAsync(system.Id));
    }

    [Fact]
    public async Task A_template_upgrade_rebuilds_them()
    {
        var system = await CreateSystemAsync(SystemInput(valuesJson: """{"vendorName":"Northwind"}"""));
        await using (var db = Database.CreateContext())
        {
            var definition = Definition(SystemDefinition.Replace(
                """{ "key": "upstream", "section": "vendor", "label": "Upstream system", "type": "recordLink", "order": 40 }""",
                """{ "key": "upstream", "section": "vendor", "label": "Upstream system", "type": "recordLink", "order": 40 }, { "key": "contractNumber", "section": "vendor", "label": "Contract number", "type": "text", "required": true, "order": 50 }""",
                StringComparison.Ordinal));
            Assert.True((await Templates(db).SaveNewVersionAsync(SystemTemplateId, 1, definition)).IsOk);
        }

        await using (var db = Context())
        {
            var result = await Records(db).UpgradeTemplateAsync(system.Id, system.ConcurrencyStamp);
            Assert.True(result.IsOk, Describe(result));
        }

        Assert.Equal([("contractNumber", "Contract number")], (await MissingAsync(system.Id)).Select(m => (m.FieldKey, m.Label)));
    }

    private async Task<List<RecordContactEntity>> ContactsAsync(Guid recordId)
    {
        await using var db = Database.CreateContext();
        return await db.RecordContacts.AsNoTracking().Where(c => c.RecordId == recordId).OrderBy(c => c.Position).ToListAsync();
    }

    private async Task<List<MissingFieldEntity>> MissingAsync(Guid recordId)
    {
        await using var db = Database.CreateContext();
        return await db.MissingFields.AsNoTracking().Where(m => m.RecordId == recordId).OrderBy(m => m.Position).ToListAsync();
    }
}
