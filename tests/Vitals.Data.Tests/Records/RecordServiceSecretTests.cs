using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Records;
using Vitals.Data.Secrets;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Records;

public sealed class RecordServiceSecretTests : RecordTestBase
{
    private static readonly Guid SftpId = Guid.Parse("0199b1a0-0000-7000-8000-0000000000a1");
    private static readonly Guid ExportId = Guid.Parse("0199b1a0-0000-7000-8000-0000000000a2");

    /// <summary>Version 2 of the system template adds a text field named like the record's own secret field.</summary>
    private const string VersionWithApiKeyText = """
        {
          "sections": [ { "key": "vendor", "title": "Vendor", "order": 40 } ],
          "fields": [
            { "key": "vendorName", "section": "vendor", "label": "Vendor name", "type": "text", "required": true, "order": 10 },
            { "key": "renewalDate", "section": "vendor", "label": "Renewal date", "type": "date", "settings": { "watch": true }, "order": 20 },
            { "key": "certificates", "section": "vendor", "label": "Certificates", "type": "list", "settings": { "itemType": "certificate" }, "order": 30 },
            { "key": "upstream", "section": "vendor", "label": "Upstream system", "type": "recordLink", "order": 40 },
            { "key": "apiKey", "section": "vendor", "label": "API key reference", "type": "text", "order": 50 }
          ]
        }
        """;

    private readonly SecretKeyRing _keys = SecretKeyRing.Create("test", [("test", SecretKeyRing.NewKey())]);

    private SecretValueService Secrets(VitalsDbContext db) => new(db, Registry, new SecretProtector(_keys), _keys, Clock, User, NullLogger<SecretValueService>.Instance);

    private static string TwoSecrets => $$"""{"secrets":[{"id":"{{SftpId}}","name":"svc_harbor_sftp"},{"id":"{{ExportId}}","name":"svc_payroll_export"}]}""";

    private async Task<RecordDetails> FeedAsync()
    {
        var system = await CreateSystemAsync();
        return await CreateComponentAsync(system.Id, ComponentInput(valuesJson: TwoSecrets));
    }

    private async Task SetAsync(Guid recordId, string fieldKey, Guid valueId, string value)
    {
        await using var db = Context();
        var result = await Secrets(db).SetAsync(recordId, fieldKey, valueId, value);
        Assert.True(result.IsOk, Describe(result));
    }

    private async Task<RecordDetails> GetAsync(Guid id)
    {
        await using var db = Context();
        return (await Records(db).GetAsync(id)).Value!;
    }

    private async Task<RecordDetails> SaveAsync(RecordInput input, Guid id)
    {
        await using var db = Context();
        var result = await Records(db).UpdateAsync(id, input);
        Assert.True(result.IsOk, Describe(result));
        return result.Value!;
    }

    [Fact]
    public async Task The_read_model_says_which_secrets_have_a_stored_value_and_the_document_does_not()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id, "secrets", SftpId, "Harbor-SFTP-2026!");

        var read = await GetAsync(feed.Id);

        Assert.True(read.ReadValues["secrets"]![0]!["hasStoredValue"]!.GetValue<bool>());
        Assert.False(read.ReadValues["secrets"]![1]!["hasStoredValue"]!.GetValue<bool>());
        Assert.Null(read.Document.Values["secrets"]![0]!["hasStoredValue"]);
    }

    [Fact]
    public async Task A_client_cannot_claim_a_stored_value()
    {
        var feed = await FeedAsync();
        var edit = Edit(feed) with { Document = Doc(TwoSecrets.Replace("\"name\":\"svc_harbor_sftp\"", "\"name\":\"svc_harbor_sftp\",\"hasStoredValue\":true", StringComparison.Ordinal)) };

        var saved = await SaveAsync(edit, feed.Id);

        Assert.False(saved.ReadValues["secrets"]![0]!["hasStoredValue"]!.GetValue<bool>());
        await using var db = Database.CreateContext();
        Assert.DoesNotContain("hasStoredValue", (await db.Records.SingleAsync(r => r.Id == feed.Id)).Document, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_secret_removed_from_the_document_loses_its_value_in_the_same_save()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id, "secrets", SftpId, "Harbor-SFTP-2026!");
        await SetAsync(feed.Id, "secrets", ExportId, "Export-2026!");
        var withValues = await GetAsync(feed.Id);

        await SaveAsync(Edit(withValues) with { Document = Doc($$"""{"secrets":[{"id":"{{ExportId}}","name":"svc_payroll_export"}]}""") }, feed.Id);

        await using var db = Database.CreateContext();
        Assert.Equal([ExportId], await db.SecretValues.Select(s => s.ItemId).ToListAsync());
        var deleted = Assert.Single(await AuditEventsAsync(), e => e.EntityType == "SecretValue" && e.Action == AuditAction.Delete);
        Assert.Equal(feed.Id, deleted.RecordId);
    }

    [Fact]
    public async Task Reordering_secrets_keeps_their_values()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id, "secrets", SftpId, "Harbor-SFTP-2026!");

        await SaveAsync(Edit(feed) with { Document = Doc($$"""{"secrets":[{"id":"{{ExportId}}","name":"svc_payroll_export"},{"id":"{{SftpId}}","name":"svc_harbor_sftp"}]}""") }, feed.Id);

        await using var db = Database.CreateContext();
        Assert.Equal([SftpId], await db.SecretValues.Select(s => s.ItemId).ToListAsync());
    }

    [Fact]
    public async Task An_upgrade_that_renames_a_record_only_secret_field_moves_its_value()
    {
        var apiKeyId = Guid.NewGuid();
        var system = await CreateSystemAsync(SystemInput() with
        {
            Document = new()
            {
                Values = Doc($$$"""{"apiKey":{"id":"{{{apiKeyId}}}","name":"Northwind API key"}}""").Values,
                ExtraFields = [new FieldDefinition { Key = "apiKey", Section = "vendor", Label = "API key", Type = "secret" }],
            },
        });
        await SetAsync(system.Id, "apiKey", apiKeyId, "nw-live-0042");
        await using (var db = Context())
        {
            Assert.True((await Templates(db).SaveNewVersionAsync(SystemTemplateId, 1, Definition(VersionWithApiKeyText))).IsOk);
        }

        await using (var db = Context())
        {
            var upgraded = await Records(db).UpgradeTemplateAsync(system.Id, system.ConcurrencyStamp);
            Assert.True(upgraded.IsOk, Describe(upgraded));
            Assert.True(upgraded.Value.Record.ReadValues["apiKeyRecord"]!["hasStoredValue"]!.GetValue<bool>());
        }

        await using (var db = Context())
        {
            Assert.Equal("nw-live-0042", (await Secrets(db).RevealAsync(system.Id, "apiKeyRecord", apiKeyId)).Value!.Value);
        }

        var moved = Assert.Single(await AuditEventsAsync(), e => e.EntityType == "SecretValue" && e.Action == AuditAction.UpgradeTemplate);
        Assert.Contains("\"fieldKey\":{\"old\":\"apiKey\",\"new\":\"apiKeyRecord\"}", moved.Changes, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Archiving_and_restoring_keep_stored_values()
    {
        var feed = await FeedAsync();
        await SetAsync(feed.Id, "secrets", SftpId, "Harbor-SFTP-2026!");

        await using (var db = Context())
        {
            Assert.True((await Records(db).ArchiveAsync(feed.Id)).IsOk);
            Assert.True((await Records(db).RestoreAsync(feed.Id)).IsOk);
        }

        Assert.True((await GetAsync(feed.Id)).ReadValues["secrets"]![0]!["hasStoredValue"]!.GetValue<bool>());
    }
}
