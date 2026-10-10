namespace Vitals.Data.Audit;

/// <summary>The <c>EntityType</c> names audit events use.</summary>
public static class AuditEntityTypes
{
    public const string System = "System";
    public const string Component = "Component";
    public const string Template = "Template";
    public const string TemplateVersion = "TemplateVersion";

    /// <summary>A template's draft (admin 6b): only its end is audited, discarded or published, with the definition it held.</summary>
    public const string TemplateDraft = "TemplateDraft";
    public const string KnowledgeEntry = "KnowledgeEntry";
    public const string Review = "Review";
    public const string Link = "Link";
    public const string Attachment = "Attachment";
    public const string SecretValue = "SecretValue";
    public const string LookupValue = "LookupValue";
    public const string Setting = "Setting";
    public const string User = "User";
    public const string UserRole = "UserRole";

    /// <summary>
    /// Sign-in activity that named no account (the audit history spec, 3.3): a user name nobody has, or a refused
    /// Microsoft sign-in that matched no account. Activity that named an account is a User event.
    /// </summary>
    public const string SignIn = "SignIn";

    /// <summary>The audit log itself (sub-project 7): a CSV download of it, and each night's clean-up of old sign-in activity.</summary>
    public const string AuditLog = "AuditLog";

    /// <summary>A bulk export of every system (sub-project 3c): started, then downloaded. Its id is the job's.</summary>
    public const string BulkExport = "BulkExport";

    /// <summary>Someone acknowledged a reminder (sub-project 5b): the note, the window and the day it stays quiet until.</summary>
    public const string ReminderAcknowledgement = "ReminderAcknowledgement";
}
