using Microsoft.EntityFrameworkCore;
using Vitals.Data.Entities;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Model;

public sealed class SecretAndAuditModelTests : IDisposable
{
    private readonly TestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Audit_events_are_indexed_by_time_record_user_action_and_entity_and_a_persons_changes_by_record()
    {
        await using var db = _database.CreateContext();

        var indexes = db.Model.FindEntityType(typeof(AuditEventEntity))!.GetIndexes()
            .Select(i => string.Join(",", i.Properties.Select(p => p.Name)))
            .Order(StringComparer.Ordinal);

        Assert.Equal(
            [
                $"{nameof(AuditEventEntity.Action)},{nameof(AuditEventEntity.At)}",
                nameof(AuditEventEntity.At),
                $"{nameof(AuditEventEntity.EntityId)},{nameof(AuditEventEntity.At)}",
                $"{nameof(AuditEventEntity.EntityType)},{nameof(AuditEventEntity.At)}",
                $"{nameof(AuditEventEntity.EntityType)},{nameof(AuditEventEntity.EntityId)}",
                $"{nameof(AuditEventEntity.RecordId)},{nameof(AuditEventEntity.At)}",
                $"{nameof(AuditEventEntity.UserId)},{nameof(AuditEventEntity.At)}",
                $"{nameof(AuditEventEntity.UserId)},{nameof(AuditEventEntity.RecordId)},{nameof(AuditEventEntity.At)},{nameof(AuditEventEntity.Action)}",
            ],
            indexes);
    }

    [Fact]
    public async Task A_record_holds_one_stored_value_per_field_and_item()
    {
        await using var db = _database.CreateContext();
        var system = await TestData.AddSystemAsync(db);
        var itemId = Guid.NewGuid();
        db.AddRange(Value(system.Id, "secrets", itemId), Value(system.Id, "apiKeys", itemId));
        await db.SaveChangesAsync();

        db.Add(Value(system.Id, "secrets", itemId));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task A_stored_value_needs_an_existing_record()
    {
        await using var db = _database.CreateContext();
        db.Add(Value(Guid.NewGuid(), "secrets", Guid.NewGuid()));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Stored_values_keep_their_bytes()
    {
        await using (var db = _database.CreateContext())
        {
            var system = await TestData.AddSystemAsync(db);
            db.Add(Value(system.Id, "secrets", Guid.NewGuid()));
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        var stored = await read.SecretValues.SingleAsync();
        Assert.Equal(new byte[] { 1, 2, 3 }, stored.Ciphertext);
        Assert.Equal(12, stored.Nonce.Length);
        Assert.Equal(16, stored.Tag.Length);
        Assert.Equal("k1", stored.KeyId);
    }

    [Fact]
    public async Task Audit_events_outlive_what_they_describe_and_store_the_action_as_text()
    {
        await using (var db = _database.CreateContext())
        {
            db.Add(new AuditEventEntity
            {
                At = TestData.Now,
                UserName = "Test",
                EntityType = "KnowledgeEntry",
                EntityId = Guid.NewGuid().ToString(),
                RecordId = Guid.NewGuid(),
                Action = AuditAction.UpgradeTemplate,
                Changes = "{}",
            });
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        Assert.Equal("UpgradeTemplate", await read.Database.SqlQueryRaw<string>("""SELECT "Action" AS "Value" FROM "AuditEvents" """).SingleAsync());
        Assert.Empty(read.Model.FindEntityType(typeof(AuditEventEntity))!.GetForeignKeys());
    }

    private static SecretValueEntity Value(Guid recordId, string fieldKey, Guid itemId) => new()
    {
        RecordId = recordId,
        FieldKey = fieldKey,
        ItemId = itemId,
        Ciphertext = [1, 2, 3],
        Nonce = new byte[12],
        Tag = new byte[16],
        KeyId = "k1",
        UpdatedAt = TestData.Now,
        UpdatedBy = "Test",
    };
}
