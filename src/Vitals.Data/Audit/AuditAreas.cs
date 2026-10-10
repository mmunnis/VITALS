using System.Linq.Expressions;
using Vitals.Data.Entities;

namespace Vitals.Data.Audit;

/// <summary>Where the Audit log files an event (the audit history spec, 3.2): its Area filter.</summary>
public enum AuditArea
{
    /// <summary>Systems and components and what hangs off them: knowledge, attachments, links, reviews, secrets, reminders acknowledged.</summary>
    Records,

    /// <summary>Templates, their versions and their drafts.</summary>
    Templates,

    /// <summary>Accounts and their roles, and their Microsoft links.</summary>
    Users,

    Lookups,

    Settings,

    /// <summary>Sign-in activity, and the daily clean-up that removes the old.</summary>
    SignIn,

    /// <summary>Records exported, bulk exports, and the audit log downloaded as CSV.</summary>
    Exports,
}

/// <summary>What an event in a record's history is about (the History tab's filter, the audit history spec, 3.1).</summary>
public enum HistoryKind
{
    /// <summary>The record itself: its fields, archiving, a template upgrade, its reminders acknowledged.</summary>
    Record,

    /// <summary>Its components (and theirs), archived ones too.</summary>
    Components,

    Knowledge,

    Attachments,

    /// <summary>Links from it and to it.</summary>
    Links,

    Reviews,

    /// <summary>Secret values set, cleared and viewed (never the values).</summary>
    Secrets,

    Exports,
}

/// <summary>The Audit log's areas, for one event and as a query's filter.</summary>
public static class AuditAreas
{
    private static readonly HashSet<string> RecordTypes =
    [
        AuditEntityTypes.System, AuditEntityTypes.Component, AuditEntityTypes.KnowledgeEntry, AuditEntityTypes.Review, AuditEntityTypes.Link,
        AuditEntityTypes.Attachment, AuditEntityTypes.SecretValue, AuditEntityTypes.ReminderAcknowledgement,
    ];

    /// <summary>The area of an event.</summary>
    public static AuditArea Of(string entityType, AuditAction action)
    {
        if (AuditActions.IsSignInAction(action) || action == AuditAction.Prune)
        {
            return AuditArea.SignIn;
        }

        if (action == AuditAction.Export || entityType == AuditEntityTypes.BulkExport)
        {
            return AuditArea.Exports;
        }

        return entityType switch
        {
            AuditEntityTypes.Template or AuditEntityTypes.TemplateVersion or AuditEntityTypes.TemplateDraft => AuditArea.Templates,
            AuditEntityTypes.User or AuditEntityTypes.UserRole => AuditArea.Users,
            AuditEntityTypes.LookupValue => AuditArea.Lookups,
            AuditEntityTypes.Setting => AuditArea.Settings,
            _ when RecordTypes.Contains(entityType) => AuditArea.Records,
            _ => AuditArea.Settings,
        };
    }

    /// <summary>The events of an area, as a query can use it: <see cref="Of"/>, said in SQL.</summary>
    public static Expression<Func<AuditEventEntity, bool>> Filter(AuditArea area) => area switch
    {
        AuditArea.SignIn => e => e.Action == AuditAction.SignIn || e.Action == AuditAction.SignOut || e.Action == AuditAction.WrongPassword
            || e.Action == AuditAction.Lockout || e.Action == AuditAction.SignInRefused || e.Action == AuditAction.Prune,
        AuditArea.Exports => e => e.Action == AuditAction.Export || e.EntityType == AuditEntityTypes.BulkExport,
        AuditArea.Records => e => e.Action != AuditAction.Export
            && (e.EntityType == AuditEntityTypes.System || e.EntityType == AuditEntityTypes.Component || e.EntityType == AuditEntityTypes.KnowledgeEntry
                || e.EntityType == AuditEntityTypes.Review || e.EntityType == AuditEntityTypes.Link || e.EntityType == AuditEntityTypes.Attachment
                || e.EntityType == AuditEntityTypes.SecretValue || e.EntityType == AuditEntityTypes.ReminderAcknowledgement),
        AuditArea.Templates => e => e.EntityType == AuditEntityTypes.Template || e.EntityType == AuditEntityTypes.TemplateVersion || e.EntityType == AuditEntityTypes.TemplateDraft,
        AuditArea.Users => e => (e.EntityType == AuditEntityTypes.User || e.EntityType == AuditEntityTypes.UserRole)
            && e.Action != AuditAction.SignIn && e.Action != AuditAction.SignOut && e.Action != AuditAction.WrongPassword
            && e.Action != AuditAction.Lockout && e.Action != AuditAction.SignInRefused,
        AuditArea.Lookups => e => e.EntityType == AuditEntityTypes.LookupValue,
        _ => e => e.EntityType == AuditEntityTypes.Setting,
    };
}
