using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Vitals.Core;
using Vitals.Data.Entities;
using Vitals.Data.Reminders;
using Vitals.Data.Settings;

namespace Vitals.Data.Audit;

/// <summary>
/// Turns the changes a SaveChanges is about to write into <see cref="AuditEventEntity"/> rows (spec 4.8). Only the
/// entities in <see cref="Rules"/> are audited; projections, counters, preferences and Identity's other tables are not.
/// Every audited property is recorded with its old and new value, except:
/// <list type="bullet">
/// <item>bookkeeping that the event itself already says (who and when) or that changes on every save (stamps), and
/// storage details (a secret's key id, nonce and tag, an attachment's file name on disk), which are left out;</item>
/// <item>values that must never be stored twice (a password hash, a secret's ciphertext, the mail relay's encrypted
/// password, the Entra app's encrypted client secret), which appear only as <c>{ "redacted": true }</c> under a plain name;</item>
/// <item>a record's document, which is reduced to the field keys whose values changed (<see cref="DocumentDiff"/>).</item>
/// </list>
/// A logo uploaded for the export theme isn't audited until a save uses it (the save is a setting change).
/// An update that changes only left-out properties writes no event.
/// </summary>
internal static class AuditCapture
{
    private static readonly HashSet<string> Bookkeeping = new(StringComparer.Ordinal)
    {
        "ConcurrencyStamp", "CreatedAt", "CreatedBy", "UpdatedAt", "UpdatedBy",
    };

    private static readonly Dictionary<Type, AuditRule> Rules = new()
    {
        [typeof(SystemRecord)] = new(AuditEntityTypes.System, e => Id(e), e => RecordIdOf(e, nameof(RecordEntity.Id))),
        [typeof(ComponentRecord)] = new(AuditEntityTypes.Component, e => Id(e), e => RecordIdOf(e, nameof(RecordEntity.Id))),
        [typeof(TemplateEntity)] = new(AuditEntityTypes.Template, e => Id(e), _ => null),
        [typeof(TemplateVersionEntity)] = new(
            AuditEntityTypes.TemplateVersion,
            e => $"{e.Property(nameof(TemplateVersionEntity.TemplateId)).CurrentValue}/{e.Property(nameof(TemplateVersionEntity.Version)).CurrentValue}",
            _ => null),
        [typeof(TemplateDraftEntity)] = new(
            AuditEntityTypes.TemplateDraft,
            e => $"{e.Property(nameof(TemplateDraftEntity.TemplateId)).CurrentValue}",
            _ => null,
            Skip: e => e.State != EntityState.Deleted),
        [typeof(KnowledgeEntryEntity)] = new(AuditEntityTypes.KnowledgeEntry, e => Id(e), e => RecordIdOf(e, nameof(KnowledgeEntryEntity.RecordId))),
        [typeof(ReviewEntity)] = new(AuditEntityTypes.Review, e => Id(e), e => RecordIdOf(e, nameof(ReviewEntity.RecordId))),
        [typeof(RecordLinkEntity)] = new(AuditEntityTypes.Link, e => Id(e), e => RecordIdOf(e, nameof(RecordLinkEntity.FromRecordId))),
        [typeof(AttachmentEntity)] = new(
            AuditEntityTypes.Attachment,
            e => Id(e),
            e => RecordIdOf(e, nameof(AttachmentEntity.RecordId)),
            Ignored: [nameof(AttachmentEntity.StoragePath)]),
        [typeof(SecretValueEntity)] = new(
            AuditEntityTypes.SecretValue,
            e => Id(e),
            e => RecordIdOf(e, nameof(SecretValueEntity.RecordId)),
            Ignored: [nameof(SecretValueEntity.Nonce), nameof(SecretValueEntity.Tag), nameof(SecretValueEntity.KeyId)],
            Redacted: new Dictionary<string, string> { [nameof(SecretValueEntity.Ciphertext)] = "value" }),
        [typeof(LookupValueEntity)] = new(AuditEntityTypes.LookupValue, e => Id(e), _ => null),
        [typeof(AppSettingEntity)] = new(
            AuditEntityTypes.Setting,
            e => (string)e.Property(nameof(AppSettingEntity.Key)).CurrentValue!,
            _ => null,
            Skip: e => ExportThemeService.IsUploadKey((string?)e.Property(nameof(AppSettingEntity.Key)).CurrentValue),
            RedactedRow: e => (string?)e.Property(nameof(AppSettingEntity.Key)).CurrentValue switch
            {
                var key when ReminderSettingsService.IsPasswordKey(key) => "password",
                var key when SignInSettingsService.IsSecretKey(key) => "clientSecret",
                _ => null,
            }),
        [typeof(VitalsUser)] = new(
            AuditEntityTypes.User,
            e => Id(e),
            _ => null,
            Ignored: [nameof(VitalsUser.NormalizedUserName), nameof(VitalsUser.NormalizedEmail), nameof(VitalsUser.SecurityStamp), nameof(VitalsUser.AccessFailedCount), nameof(VitalsUser.LastSignInAt), nameof(VitalsUser.LastSignInWith), nameof(VitalsUser.LastMicrosoftSignInAt)],
            Redacted: new Dictionary<string, string> { [nameof(VitalsUser.PasswordHash)] = "password" }),
        [typeof(ReminderAcknowledgementEntity)] = new(
            AuditEntityTypes.ReminderAcknowledgement,
            e => Id(e),
            e => RecordIdOf(e, nameof(ReminderAcknowledgementEntity.RecordId)),
            Ignored: [nameof(ReminderAcknowledgementEntity.At), nameof(ReminderAcknowledgementEntity.UserId), nameof(ReminderAcknowledgementEntity.UserName)]),
        [typeof(IdentityUserRole<Guid>)] = new(
            AuditEntityTypes.UserRole,
            e => $"{e.Property(nameof(IdentityUserRole<Guid>.UserId)).CurrentValue}/{e.Property(nameof(IdentityUserRole<Guid>.RoleId)).CurrentValue}",
            _ => null),
    };

    /// <summary>The entity types whose changes are audited.</summary>
    public static IReadOnlyCollection<Type> AuditedTypes => Rules.Keys;

    /// <summary>
    /// The names under which an audited entity's properties appear in events, in model order: recorded properties by
    /// their camelCase name, redacted ones by their plain name. Bookkeeping and ignored properties are not listed.
    /// </summary>
    public static IReadOnlyList<string> RecordedNames(IEntityType entityType)
    {
        var rule = Rules[entityType.ClrType];
        return entityType.GetProperties()
            .Select(p => p.Name)
            .Where(name => !Bookkeeping.Contains(name) && !rule.Ignored.Contains(name))
            .Select(name => rule.Redacted.TryGetValue(name, out var redacted) ? redacted : JsonNamingPolicy.CamelCase.ConvertName(name))
            .ToList();
    }

    /// <summary>Adds an event for every audited change in <paramref name="db"/>'s change tracker.</summary>
    public static void Capture(VitalsDbContext db, ICurrentUser user, DateTime at)
    {
        // A save that failed and is being retried still holds the events captured for it: drop them and start again.
        foreach (var stale in db.Audit.Captured)
        {
            var entry = db.Entry(stale);
            if (entry.State == EntityState.Added)
            {
                entry.State = EntityState.Detached;
            }
        }

        db.Audit.Captured.Clear();
        db.ChangeTracker.DetectChanges();

        var userName = UserStamp.Name(user);
        var entries = db.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();
        foreach (var entry in entries)
        {
            if (!Rules.TryGetValue(entry.Metadata.ClrType, out var rule) || rule.Skip?.Invoke(entry) == true)
            {
                continue;
            }

            var label = db.Audit.For(entry.Entity);
            var changes = Changes(db, entry, rule);
            if ((changes.Count == 0 && label is null) || LockoutOnly(entry, changes, user, label))
            {
                continue;
            }

            var audit = new AuditEventEntity
            {
                At = at,
                UserId = user.UserId,
                UserName = userName,
                EntityType = rule.EntityType,
                EntityId = Text.Truncate(rule.EntityId(entry), ColumnLengths.AuditEntityId),
                RecordId = rule.RecordId(entry),
                Action = label ?? entry.State switch
                {
                    EntityState.Added => AuditAction.Create,
                    EntityState.Deleted => AuditAction.Delete,
                    _ => AuditAction.Update,
                },
                Changes = changes.ToJsonString(VitalsJson.Options),
            };
            db.AuditEvents.Add(audit);
            db.Audit.Captured.Add(audit);
        }
    }

    /// <summary>An old/new pair: only <c>new</c> for something created, only <c>old</c> for something deleted.</summary>
    public static JsonObject Pair(bool hasOld, JsonNode? old, bool hasNew, JsonNode? current)
    {
        var pair = new JsonObject();
        if (hasOld)
        {
            pair["old"] = old?.DeepClone();
        }

        if (hasNew)
        {
            pair["new"] = current?.DeepClone();
        }

        return pair;
    }

    private static JsonObject Changes(VitalsDbContext db, EntityEntry entry, AuditRule rule)
    {
        var changes = new JsonObject();
        var added = entry.State == EntityState.Added;
        var deleted = entry.State == EntityState.Deleted;
        var redactedRow = rule.RedactedRow?.Invoke(entry);
        foreach (var property in entry.Properties)
        {
            var name = property.Metadata.Name;
            if (Bookkeeping.Contains(name) || rule.Ignored.Contains(name))
            {
                continue;
            }

            if (redactedRow is not null && !property.Metadata.IsPrimaryKey())
            {
                if (added || deleted || !property.Metadata.GetValueComparer().Equals(property.OriginalValue, property.CurrentValue))
                {
                    changes[redactedRow] = new JsonObject { ["redacted"] = true };
                }

                continue;
            }

            var old = added ? null : property.OriginalValue;
            var current = deleted ? null : property.CurrentValue;
            var changed = added || deleted || !property.Metadata.GetValueComparer().Equals(old, current);
            if (!changed || (added && current is null) || (deleted && old is null))
            {
                continue;
            }

            if (rule.Redacted.TryGetValue(name, out var redactedName))
            {
                changes[redactedName] = new JsonObject { ["redacted"] = true };
            }
            else if (entry.Entity is RecordEntity && name == nameof(RecordEntity.Document))
            {
                if (DocumentDiff.Of(old as string, current as string) is { } diff)
                {
                    changes["document"] = diff;
                }
            }
            else
            {
                changes[JsonNamingPolicy.CamelCase.ConvertName(name)] = Pair(!added, ToJson(old), !deleted, ToJson(current));
            }
        }

        if (entry.Entity is IdentityUserRole<Guid> userRole && RoleName(db, userRole.RoleId) is { } role)
        {
            changes["role"] = Pair(deleted, JsonValue.Create(role), added, JsonValue.Create(role));
        }

        return changes;
    }

    /// <summary>
    /// A wrong password locking an account out, which Identity saves as nobody (the request isn't signed in): the sign-in
    /// log's Lockout event says it, with the browser's address, so the bare change of <c>lockoutEnd</c> isn't recorded
    /// twice (sub-project 7). An Administrator's change of it (a password reset ends a lockout) is still recorded.
    /// </summary>
    private static bool LockoutOnly(EntityEntry entry, JsonObject changes, ICurrentUser user, AuditAction? label) =>
        entry.Entity is VitalsUser && entry.State == EntityState.Modified && user.UserId is null && label is null
        && changes.Count == 1 && changes.ContainsKey("lockoutEnd");

    /// <summary>The role's name, when the role is tracked (Identity loads it to add or remove a user's role).</summary>
    private static string? RoleName(VitalsDbContext db, Guid roleId) =>
        db.ChangeTracker.Entries<IdentityRole<Guid>>().FirstOrDefault(r => r.Entity.Id == roleId)?.Entity.Name;

    private static JsonNode? ToJson(object? value) =>
        value is null ? null : JsonSerializer.SerializeToNode(value, value.GetType(), VitalsJson.Options);

    private static string Id(EntityEntry entry) => entry.Property("Id").CurrentValue?.ToString() ?? string.Empty;

    private static Guid? RecordIdOf(EntityEntry entry, string property) => (Guid?)entry.Property(property).CurrentValue;

    /// <param name="Ignored">Properties never recorded.</param>
    /// <param name="Redacted">Properties recorded only as changed, under the given name, never with their values.</param>
    /// <param name="Skip">Rows of the type that are not audited at all (a logo waiting for the export theme's next save).</param>
    /// <param name="RedactedRow">
    /// For rows whose every value is secret (the mail relay's password setting), the name they are recorded as changed under, never with their values.
    /// </param>
    private sealed record AuditRule(
        string EntityType,
        Func<EntityEntry, string> EntityId,
        Func<EntityEntry, Guid?> RecordId,
        string[]? Ignored = null,
        IReadOnlyDictionary<string, string>? Redacted = null,
        Func<EntityEntry, bool>? Skip = null,
        Func<EntityEntry, string?>? RedactedRow = null)
    {
        public string[] Ignored { get; } = Ignored ?? [];

        public IReadOnlyDictionary<string, string> Redacted { get; } = Redacted ?? new Dictionary<string, string>();
    }
}
