using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Templates;

namespace Vitals.Data.Secrets;

/// <summary>A secret's value, shown to an editor who asked to see it.</summary>
public sealed record RevealedSecret(string Value);

/// <summary>
/// Stored secret values (spec 4.7): set, clear and reveal the value of a secret that is in the record's saved document,
/// as a single secret field or an item of a list of secrets. Values are encrypted by <see cref="SecretProtector"/> and
/// never returned anywhere but <see cref="RevealAsync"/>, which writes a Reveal audit event before it answers. Setting
/// and clearing are audited by the interceptor without the value. None of this touches the record itself: its stamp,
/// UpdatedAt and archive batch stay as they are. Archived records are read-only, but their values can still be revealed.
/// A value set while the record is saved without its secret is removed again, so no value outlives its secret.
/// </summary>
public sealed class SecretValueService(
    VitalsDbContext db,
    FieldTypeRegistry registry,
    SecretProtector protector,
    SecretKeyRing keys,
    TimeProvider clock,
    ICurrentUser user,
    ILogger<SecretValueService> logger)
{
    public const int MaxValueLength = 10_000;
    public const string RecordMissingMessage = "This system or component does not exist.";
    public const string SecretMissingMessage = "This secret is not in the saved record. Save the record first, then set its value.";
    public const string NoValueMessage = "No value is stored for this secret.";
    public const string ArchivedMessage = "This record is archived. Restore it before changing its secrets.";
    public const string UnreadableMessage = "This value cannot be read with the keys the server has. An administrator can find the reason in the server's log.";

    /// <summary>Encrypts and stores the value of the secret <paramref name="valueId"/> in field <paramref name="fieldKey"/>, replacing any value it had.</summary>
    public async Task<OperationResult<SecretSlot>> SetAsync(Guid recordId, string fieldKey, Guid valueId, string? value, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(value))
        {
            return OperationResult<SecretSlot>.Invalid("value", "Enter the secret's value. To remove it, clear it instead.");
        }

        if (value.Length > MaxValueLength)
        {
            return OperationResult<SecretSlot>.Invalid("value", $"Use at most {MaxValueLength} characters.");
        }

        if (!SecretProtector.CanEncode(value))
        {
            return OperationResult<SecretSlot>.Invalid("value", "This value contains characters that can't be stored.");
        }

        var slot = new SecretSlot(fieldKey, valueId);
        if (await LocateAsync(recordId, slot, changing: true, cancellationToken) is { Refusal: { } refusal })
        {
            return refusal.As<SecretSlot>();
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var by = UserStamp.Name(user);
        for (var attempt = 1; ; attempt++)
        {
            var encrypted = protector.Encrypt(value, recordId, valueId);
            if (await StoredAsync(recordId, slot, cancellationToken) is { } row)
            {
                row.Ciphertext = encrypted.Ciphertext;
                row.Nonce = encrypted.Nonce;
                row.Tag = encrypted.Tag;
                row.KeyId = encrypted.KeyId;
                row.UpdatedAt = now;
                row.UpdatedBy = by;
            }
            else
            {
                db.SecretValues.Add(new SecretValueEntity
                {
                    RecordId = recordId,
                    FieldKey = fieldKey,
                    ItemId = valueId,
                    Ciphertext = encrypted.Ciphertext,
                    Nonce = encrypted.Nonce,
                    Tag = encrypted.Tag,
                    KeyId = encrypted.KeyId,
                    UpdatedAt = now,
                    UpdatedBy = by,
                });
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                break;
            }
            catch (DbUpdateException) when (attempt == 1)
            {
                // Someone stored a value for this secret at the same moment (the unique index refused this insert), or
                // cleared it (the update found no row): start again from what is stored now, once. A second failure is
                // rethrown.
                db.ChangeTracker.Clear();
            }
        }

        // The record may have been saved without this secret (or upgraded, renaming its field) since it was located:
        // then the value must not outlive it.
        if (await LocateAsync(recordId, slot, changing: false, cancellationToken) is { Refusal: { } gone })
        {
            await DeleteStoredAsync(recordId, slot, cancellationToken);
            return gone.As<SecretSlot>();
        }

        return OperationResult<SecretSlot>.Ok(slot);
    }

    /// <summary>Deletes the stored value, if there is one. The secret itself stays in the document.</summary>
    public async Task<OperationResult<SecretSlot>> ClearAsync(Guid recordId, string fieldKey, Guid valueId, CancellationToken cancellationToken = default)
    {
        var slot = new SecretSlot(fieldKey, valueId);
        if (await LocateAsync(recordId, slot, changing: true, cancellationToken) is { Refusal: { } refusal })
        {
            return refusal.As<SecretSlot>();
        }

        await DeleteStoredAsync(recordId, slot, cancellationToken);
        return OperationResult<SecretSlot>.Ok(slot);
    }

    /// <summary>Decrypts the stored value. A Reveal audit event (who, when, which record and secret) is saved first.</summary>
    public async Task<OperationResult<RevealedSecret>> RevealAsync(Guid recordId, string fieldKey, Guid valueId, CancellationToken cancellationToken = default)
    {
        var slot = new SecretSlot(fieldKey, valueId);
        var located = await LocateAsync(recordId, slot, changing: false, cancellationToken);
        if (located.Refusal is { } refusal)
        {
            return refusal.As<RevealedSecret>();
        }

        if (await StoredAsync(recordId, slot, cancellationToken) is not { } row)
        {
            return OperationResult<RevealedSecret>.NotFound(NoValueMessage);
        }

        string value;
        try
        {
            value = protector.Decrypt(new EncryptedSecret(row.Ciphertext, row.Nonce, row.Tag, row.KeyId), recordId, valueId);
        }
        catch (Exception ex) when (ex is InvalidOperationException or CryptographicException)
        {
            // A key that is no longer configured, or bytes changed in the database. The messages name key ids, never keys.
            logger.LogError(ex, "The value of secret {ItemId} in field {FieldKey} of record {RecordId} could not be read.", valueId, fieldKey, recordId);
            return OperationResult<RevealedSecret>.Conflict(UnreadableMessage);
        }

        db.AuditEvents.Add(new AuditEventEntity
        {
            At = clock.GetUtcNow().UtcDateTime,
            UserId = user.UserId,
            UserName = UserStamp.Name(user),
            EntityType = AuditEntityTypes.SecretValue,
            EntityId = row.Id.ToString(),
            RecordId = recordId,
            Action = AuditAction.Reveal,
            Changes = new JsonObject
            {
                ["fieldKey"] = fieldKey,
                ["itemId"] = valueId.ToString(),
                ["name"] = located.Secret?["name"]?.DeepClone(),
            }.ToJsonString(),
        });
        await db.SaveChangesAsync(cancellationToken);
        return OperationResult<RevealedSecret>.Ok(new RevealedSecret(value));
    }

    /// <summary>
    /// Key ids that stored values were encrypted with but that are not configured, with how many values use each. Those
    /// values cannot be revealed until the key is configured again.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, int>> UnreadableKeysAsync(CancellationToken cancellationToken = default)
    {
        var used = await db.SecretValues
            .AsNoTracking()
            .GroupBy(s => s.KeyId)
            .Select(g => new { KeyId = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        return used.Where(u => !keys.Has(u.KeyId)).ToDictionary(u => u.KeyId, u => u.Count, StringComparer.Ordinal);
    }

    /// <summary>
    /// The record must exist (and, for a change, be active), and the secret must be in its saved document. Reads the
    /// stored document, never the client's.
    /// </summary>
    private async Task<Located> LocateAsync(Guid recordId, SecretSlot slot, bool changing, CancellationToken cancellationToken)
    {
        var record = await db.Records
            .AsNoTracking()
            .Where(r => r.Id == recordId)
            .Select(r => new { r.TemplateId, r.TemplateVersion, r.Document, r.IsArchived })
            .SingleOrDefaultAsync(cancellationToken);
        if (record is null)
        {
            return new Located(null, new Refusal(OperationStatus.NotFound, RecordMissingMessage));
        }

        if (changing && record.IsArchived)
        {
            return new Located(null, new Refusal(OperationStatus.Conflict, ArchivedMessage));
        }

        var definition = TemplateDefinitionJson.Deserialize(await db.TemplateVersions
            .AsNoTracking()
            .Where(v => v.TemplateId == record.TemplateId && v.Version == record.TemplateVersion)
            .Select(v => v.Definition)
            .SingleAsync(cancellationToken));
        var document = RecordDocument.FromJson(record.Document);
        return SecretSlots.Locate(document, EffectiveLayout.Build(definition, document), registry, slot) is { } secret
            ? new Located(secret, null)
            : new Located(null, new Refusal(OperationStatus.NotFound, SecretMissingMessage));
    }

    /// <summary>Deletes the stored value of <paramref name="slot"/>, if there is one.</summary>
    private async Task DeleteStoredAsync(Guid recordId, SecretSlot slot, CancellationToken cancellationToken)
    {
        if (await StoredAsync(recordId, slot, cancellationToken) is not { } row)
        {
            return;
        }

        db.SecretValues.Remove(row);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone else deleted it first (a clear, or a save that removed the secret): it is gone either way.
            db.ChangeTracker.Clear();
        }
    }

    /// <summary>The stored row. Field keys are compared exactly in memory: SQL Server would ignore their case.</summary>
    private async Task<SecretValueEntity?> StoredAsync(Guid recordId, SecretSlot slot, CancellationToken cancellationToken) =>
        (await db.SecretValues.Where(s => s.RecordId == recordId && s.ItemId == slot.ValueId).ToListAsync(cancellationToken))
            .SingleOrDefault(s => s.FieldKey == slot.FieldKey);

    private sealed record Located(JsonObject? Secret, Refusal? Refusal);

    private sealed record Refusal(OperationStatus Status, string Message)
    {
        public OperationResult<T> As<T>()
            where T : notnull =>
            Status == OperationStatus.NotFound ? OperationResult<T>.NotFound(Message) : OperationResult<T>.Conflict(Message);
    }
}
