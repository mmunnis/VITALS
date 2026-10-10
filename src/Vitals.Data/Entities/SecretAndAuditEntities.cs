namespace Vitals.Data.Entities;

/// <summary>
/// The stored value of a secret (spec 4.7), encrypted with AES-256-GCM. The record document holds only the secret's
/// description (name, used by, location, owner, expiry); the value lives here, keyed by the record, the field and the
/// secret's own id (<see cref="ItemId"/>, the value id of spec 4.3). Never returned by record reads and never indexed;
/// its value is never logged or audited.
/// </summary>
public sealed class SecretValueEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid RecordId { get; set; }

    public required string FieldKey { get; set; }

    /// <summary>The secret value's <c>id</c> in the document, whether it is a single field or a list item.</summary>
    public Guid ItemId { get; set; }

    public required byte[] Ciphertext { get; set; }

    /// <summary>12 random bytes, new for every encryption.</summary>
    public required byte[] Nonce { get; set; }

    /// <summary>The 16-byte GCM authentication tag.</summary>
    public required byte[] Tag { get; set; }

    /// <summary>The configured key (Secrets:Keys:{KeyId}) the value was encrypted with, so keys can be rotated.</summary>
    public required string KeyId { get; set; }

    public DateTime UpdatedAt { get; set; }

    public required string UpdatedBy { get; set; }
}

/// <summary>What an audit event records (spec 4.8).</summary>
public enum AuditAction
{
    Create,
    Update,
    Delete,
    Reveal,
    Review,
    UpgradeTemplate,
    Archive,
    Restore,
    PasswordReset,

    /// <summary>A record was exported (sub-project 3): the format, the options and the file name are in the event.</summary>
    Export,

    /// <summary>A template's draft was published as its next version (admin 6b): the template's and the draft's events.</summary>
    Publish,

    /// <summary>An account was linked to a Microsoft identity at its first Microsoft sign-in (the SSO spec, 3.1).</summary>
    Link,

    /// <summary>An Administrator unlinked an account from its Microsoft identity (the SSO spec, 3.3).</summary>
    Unlink,

    /// <summary>
    /// Someone signed in, with Microsoft or a password (the audit history spec, 3.3). Before sub-project 7 only an
    /// Administrator's password sign-in while sign-in is SSO only (break-glass) was logged; it still says so.
    /// </summary>
    SignIn,

    /// <summary>A Microsoft sign-in was refused: why, and the Microsoft account it named (the SSO spec, 3.1).</summary>
    SignInRefused,

    /// <summary>Someone chose Sign out (the audit history spec, 3.3); sessions that time out aren't logged.</summary>
    SignOut,

    /// <summary>A password sign-in with a wrong password, or a user name no account has (only its first two characters and its length).</summary>
    WrongPassword,

    /// <summary>A wrong password locked the account out, or someone tried while it was locked out.</summary>
    Lockout,

    /// <summary>The daily clean-up removed sign-in activity older than the period Settings keeps it for (the audit history spec, 3.4).</summary>
    Prune,
}

/// <summary>
/// One change to an audited entity, or one domain action (spec 4.8). Written in the same SaveChanges as the change
/// itself, so a change and its event commit or fail together. Has no foreign keys: history outlives what it describes.
/// </summary>
public sealed class AuditEventEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public DateTime At { get; set; }

    /// <summary>The acting user, or null when the application acted on its own behalf (startup, seeding, sign-in).</summary>
    public Guid? UserId { get; set; }

    public required string UserName { get; set; }

    /// <summary>System, Component, Template, TemplateVersion, KnowledgeEntry, Review, Link, Attachment, SecretValue, LookupValue, Setting, User or UserRole.</summary>
    public required string EntityType { get; set; }

    /// <summary>The entity's key as text: a Guid, a setting's key, or a composite key joined with '/' ("{templateId}/{version}").</summary>
    public required string EntityId { get; set; }

    /// <summary>The system or component the entity belongs to, so a record's history is one query. Null for templates, lookups, settings and users.</summary>
    public Guid? RecordId { get; set; }

    public AuditAction Action { get; set; }

    /// <summary>
    /// A JSON object. For changes: each audited property with its <c>old</c> and <c>new</c> value (only <c>new</c> on
    /// Create, only <c>old</c> on Delete, only the changed properties on Update), <c>{ "redacted": true }</c> for a
    /// property whose value is never recorded (a password, a secret value), and for a record's document the changed
    /// field keys with their old and new values. For Reveal: the secret's field key, item id and name. For Export: the
    /// format, the file name and the options (components, knowledge entries, attachments, sensitive fields).
    /// </summary>
    public required string Changes { get; set; }
}
