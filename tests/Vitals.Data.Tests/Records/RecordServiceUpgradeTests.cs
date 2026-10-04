using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Records;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Records;

public sealed class RecordServiceUpgradeTests : RecordTestBase
{
    /// <summary>Version 2 drops the record link, adds a required contract number and a watched support end date.</summary>
    private const string Version2 = """
        {
          "sections": [ { "key": "vendor", "title": "Vendor", "order": 40 } ],
          "fields": [
            { "key": "vendorName", "section": "vendor", "label": "Vendor name", "type": "text", "required": true, "order": 10 },
            { "key": "renewalDate", "section": "vendor", "label": "Renewal date", "type": "date", "settings": { "watch": true }, "order": 20 },
            { "key": "certificates", "section": "vendor", "label": "Certificates", "type": "list", "settings": { "itemType": "certificate" }, "order": 30 },
            { "key": "contractNumber", "section": "vendor", "label": "Contract number", "type": "text", "required": true, "order": 50 },
            { "key": "supportEnds", "section": "vendor", "label": "Support ends", "type": "date", "settings": { "watch": true }, "order": 60 }
          ]
        }
        """;

    private async Task SaveVersionAsync(string definitionJson, int expectedVersion = 1)
    {
        await using var db = Database.CreateContext();
        var result = await Templates(db).SaveNewVersionAsync(SystemTemplateId, expectedVersion, Definition(definitionJson));
        Assert.True(result.IsOk, Describe(result));
    }

    private async Task<OperationResult<UpgradeOutcome>> UpgradeAsync(Guid id, Guid stamp)
    {
        await using var db = Database.CreateContext();
        return await Records(db).UpgradeTemplateAsync(id, stamp);
    }

    [Fact]
    public async Task Upgrading_moves_the_record_to_the_newest_version_without_losing_data()
    {
        var erp = await CreateSystemAsync(SystemInput("Riverton ERP"));
        var created = await CreateSystemAsync(SystemInput() with
        {
            Document = new()
            {
                Values = Doc($$"""
                    { "vendorName": "Northwind", "supportEnds": "2027-06-30", "upstream": { "recordId": "{{erp.Id}}", "linkType": "depends-on" } }
                    """).Values,
                ExtraFields = [new FieldDefinition { Key = "supportEnds", Section = "vendor", Label = "Support ends", Type = "date" }],
            },
        });
        await SaveVersionAsync(Version2);

        var result = await UpgradeAsync(created.Id, created.ConcurrencyStamp);

        Assert.True(result.IsOk, Describe(result));
        var record = result.Value.Record;
        Assert.Empty(result.Value.Errors);
        Assert.Equal((2, 2), (record.TemplateVersion, record.TemplateCurrentVersion));
        Assert.NotEqual(created.ConcurrencyStamp, record.ConcurrencyStamp);
        Assert.Equal(["upstream"], record.Document.ExtraFields.Select(f => f.Key));
        Assert.Equal("depends-on", record.Document.Values["upstream"]!["linkType"]!.GetValue<string>());
        Assert.Equal("2027-06-30", record.Document.Values["supportEnds"]!.GetValue<string>());
        Assert.Equal(["contractNumber"], record.MissingRequired);

        await using var db = Database.CreateContext();
        var watch = await db.ExpiryWatches.SingleAsync(w => w.RecordId == created.Id);
        Assert.Equal(("supportEnds", new DateOnly(2027, 6, 30)), (watch.FieldKey, watch.ExpiresOn));
    }

    [Fact]
    public async Task Values_that_fail_the_new_versions_stricter_settings_are_saved_and_reported()
    {
        var created = await CreateSystemAsync(SystemInput(valuesJson: """{"vendorName":"Northwind HR"}"""));
        await SaveVersionAsync(Version2.Replace("\"type\": \"text\", \"required\": true, \"order\": 10", "\"type\": \"text\", \"settings\": { \"maxLength\": 5 }, \"required\": true, \"order\": 10", StringComparison.Ordinal));

        var result = await UpgradeAsync(created.Id, created.ConcurrencyStamp);

        Assert.True(result.IsOk, Describe(result));
        Assert.Equal(new FieldError("values.vendorName", "Must be 5 characters or fewer."), Assert.Single(result.Value.Errors));
        Assert.Equal((2, "Northwind HR"), (result.Value.Record.TemplateVersion, result.Value.Record.Document.Values["vendorName"]!.GetValue<string>()));
    }

    [Fact]
    public async Task A_value_this_build_cannot_understand_is_carried_into_its_renamed_field()
    {
        var created = await CreateSystemAsync();
        await using (var db = Database.CreateContext())
        {
            var stored = await db.Records.SingleAsync(r => r.Id == created.Id);
            stored.Document = """
                {"schemaVersion":1,"values":{"legacy":{"beam":"blue"}},
                 "extraFields":[{"key":"legacy","section":"overview","label":"Legacy","type":"hologram"}]}
                """;
            await db.SaveChangesAsync();
        }

        await SaveVersionAsync(Version2.Replace(
            "\"fields\": [",
            "\"fields\": [ { \"key\": \"legacy\", \"section\": \"vendor\", \"label\": \"Legacy notes\", \"type\": \"text\", \"order\": 70 },",
            StringComparison.Ordinal));

        var result = await UpgradeAsync(created.Id, created.ConcurrencyStamp);

        Assert.True(result.IsOk, Describe(result));
        var document = result.Value.Record.Document;
        Assert.Null(document.Values["legacy"]);
        Assert.Equal("""{"beam":"blue"}""", document.Values["legacyRecord"]!.ToJsonString());
        Assert.Equal(("legacyRecord", "hologram"), (Assert.Single(document.ExtraFields).Key, document.ExtraFields[0].Type));
    }

    [Fact]
    public async Task A_record_already_on_the_newest_version_is_left_as_it_is()
    {
        var created = await CreateSystemAsync();

        var result = await UpgradeAsync(created.Id, created.ConcurrencyStamp);

        Assert.Equal((1, created.ConcurrencyStamp), (result.Value!.Record.TemplateVersion, result.Value.Record.ConcurrencyStamp));
    }

    [Fact]
    public async Task A_stale_stamp_is_a_conflict_that_carries_the_current_stamp()
    {
        var created = await CreateSystemAsync();
        await SaveVersionAsync(Version2);

        var result = await UpgradeAsync(created.Id, Guid.NewGuid());

        Assert.Equal((OperationStatus.Conflict, created.ConcurrencyStamp), (result.Status, result.CurrentStamp));
    }

    [Fact]
    public async Task An_archived_record_cannot_be_upgraded()
    {
        var created = await CreateSystemAsync();
        await SaveVersionAsync(Version2);
        RecordDetails archived;
        await using (var db = Database.CreateContext())
        {
            archived = (await Records(db).ArchiveAsync(created.Id)).Value!;
        }

        var result = await UpgradeAsync(created.Id, archived.ConcurrencyStamp);

        Assert.Equal((OperationStatus.Conflict, "This record is archived. Restore it before changing it."), (result.Status, result.Message));
    }

    [Fact]
    public async Task A_record_may_move_to_the_newest_version_of_a_template_archived_since()
    {
        var created = await CreateSystemAsync();
        await SaveVersionAsync(Version2);
        RecordDetails restored;
        await using (var db = Database.CreateContext())
        {
            Assert.True((await Records(db).ArchiveAsync(created.Id)).IsOk);
            Assert.True((await Templates(db).ArchiveAsync(SystemTemplateId)).IsOk);
            restored = (await Records(db).RestoreAsync(created.Id)).Value!;
        }

        var result = await UpgradeAsync(created.Id, restored.ConcurrencyStamp);

        Assert.True(result.IsOk, Describe(result));
        Assert.Equal(2, result.Value.Record.TemplateVersion);
    }

    [Fact]
    public async Task Upgrading_a_missing_record_is_not_found()
    {
        var result = await UpgradeAsync(Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal((OperationStatus.NotFound, "This system or component does not exist."), (result.Status, result.Message));
    }

    [Fact]
    public async Task A_structural_error_in_the_stored_document_stops_the_upgrade_and_saves_nothing()
    {
        var created = await CreateSystemAsync();
        await using (var db = Database.CreateContext())
        {
            var stored = await db.Records.SingleAsync(r => r.Id == created.Id);
            stored.Document = """
                {"schemaVersion":1,"values":{},"extraFields":[{"key":"Bad Key","section":"overview","label":"Odd","type":"text"}]}
                """;
            await db.SaveChangesAsync();
        }

        await SaveVersionAsync(Version2);

        var result = await UpgradeAsync(created.Id, created.ConcurrencyStamp);

        Assert.Equal(OperationStatus.Invalid, result.Status);
        Assert.All(result.Errors, e => Assert.DoesNotContain("values.", e.Path, StringComparison.Ordinal));
        await using var read = Database.CreateContext();
        var after = await read.Records.AsNoTracking().SingleAsync(r => r.Id == created.Id);
        Assert.Equal((1, created.ConcurrencyStamp), (after.TemplateVersion, after.ConcurrencyStamp));
    }

    [Fact]
    public async Task A_rival_save_that_lands_first_makes_the_upgrade_a_conflict_that_carries_its_stamp()
    {
        var created = await CreateSystemAsync();
        await SaveVersionAsync(Version2);
        Guid rivalStamp = default;
        var rival = new BeforeFirstSave(async () =>
        {
            await using var other = Database.CreateContext();
            rivalStamp = (await Records(other).UpdateAsync(created.Id, Edit(created) with { Name = "Harbor HR (rival)" })).Value!.ConcurrencyStamp;
        });

        OperationResult<UpgradeOutcome> result;
        await using (var db = Database.CreateContext(rival))
        {
            result = await Records(db).UpgradeTemplateAsync(created.Id, created.ConcurrencyStamp);
        }

        Assert.Equal((OperationStatus.Conflict, rivalStamp), (result.Status, result.CurrentStamp));
        await using var read = Database.CreateContext();
        var stored = await read.Records.AsNoTracking().SingleAsync(r => r.Id == created.Id);
        Assert.Equal((1, "Harbor HR (rival)"), (stored.TemplateVersion, stored.Name));
    }
}
