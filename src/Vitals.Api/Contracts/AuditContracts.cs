using System.Text.Json.Nodes;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Records;

namespace Vitals.Api.Contracts;

/// <summary>
/// One audit event (spec 4.8). <see cref="Changes"/> holds, for each changed property, its <c>old</c> and <c>new</c>
/// value (only <c>new</c> when something was created, only <c>old</c> when it was deleted); <c>{ "redacted": true }</c>
/// for a password or a secret value, whose values are never recorded; and for a record's <c>document</c>, the field
/// keys whose values changed. A reveal records the secret's <c>fieldKey</c>, <c>itemId</c> and <c>name</c>.
/// </summary>
/// <param name="UserId">The acting user, or null when VITALS acted on its own (startup, sign-in lockouts).</param>
/// <param name="EntityId">The entity's key as text; a composite key is joined with '/' (<c>{templateId}/{version}</c>).</param>
/// <param name="RecordId">The system or component the entity belongs to, if any.</param>
public sealed record AuditEventResponse(
    Guid Id,
    DateTime At,
    Guid? UserId,
    string UserName,
    string EntityType,
    string EntityId,
    Guid? RecordId,
    AuditAction Action,
    JsonObject Changes)
{
    public static AuditEventResponse From(AuditEventDetails e) =>
        new(e.Id, e.At, e.UserId, e.UserName, e.EntityType, e.EntityId, e.RecordId, e.Action, e.Changes);

    public static PagedResult<AuditEventResponse> Page(PagedResult<AuditEventDetails> page) =>
        new(page.Items.Select(From).ToList(), page.Total, page.Page, page.PageSize);
}

/// <summary>
/// One save (sub-project 7): the events one SaveChanges wrote, by one person at one moment, which both logs show as one
/// entry. An account's save and its roles' save (Identity writes them one after the other) are one save.
/// </summary>
/// <param name="UserId">Who made it: the account, or null when VITALS acted on its own or nobody was signed in.</param>
/// <param name="UserName">Their name as it was recorded.</param>
public sealed record AuditSaveResponse(DateTime At, Guid? UserId, string UserName, IReadOnlyList<AuditSaveEventResponse> Events);

/// <summary>
/// One event of a save, with what it was about by name and the labels of the fields it changed.
/// </summary>
/// <param name="Area">Where the Audit log files it.</param>
/// <param name="What">The name of what changed, as it is now when it still exists: a record's name, a knowledge entry's number and title, a file's name, a template's name, an account's name, a lookup value, a setting.</param>
/// <param name="Changes">The event's changes, as <c>GET audit</c> returns them.</param>
/// <param name="Fields">The template fields (and record-only fields) the event names, in the record's order, labelled from the template version in force when it was saved.</param>
/// <param name="Template">For a system's or component's own event: the template version in force (and the one before, for a template upgrade).</param>
/// <param name="Kind">In a record's history: what it is about there.</param>
public sealed record AuditSaveEventResponse(
    Guid Id,
    string EntityType,
    string EntityId,
    Guid? RecordId,
    AuditAction Action,
    AuditArea Area,
    string What,
    JsonObject Changes,
    IReadOnlyList<AuditFieldResponse> Fields,
    AuditTemplateResponse? Template,
    HistoryKind? Kind);

/// <summary>A field an event changed, by its label in the template version in force (or the record's own field), falling back to its key.</summary>
/// <param name="Section">The title of its section.</param>
/// <param name="Type">Its field type (<c>GET field-types</c>), with its settings: a list's item type, a table's columns.</param>
/// <param name="InBefore">For a template upgrade: the version before has it.</param>
/// <param name="InAfter">For a template upgrade: the version after has it.</param>
public sealed record AuditFieldResponse(string Key, string Label, string? Section, string Type, JsonObject? Settings, bool InBefore, bool InAfter);

/// <param name="FromVersion">For a template upgrade, the version it moved from.</param>
public sealed record AuditTemplateResponse(Guid Id, string Name, int Version, int? FromVersion);

/// <summary>A system or component a page of saves names, as it is now.</summary>
public sealed record AuditRecordRefResponse(Guid Id, RecordKind Kind, string Name, Guid? SystemId, string? SystemName, bool IsArchived);

/// <summary>An account a page of saves names, as it is now: its name, user name and highest role.</summary>
public sealed record AuditAccountRefResponse(Guid Id, string DisplayName, string UserName, string? Email, string? Role, bool IsActive);

/// <summary>
/// A page of saves, newest first (sub-project 7): the Audit log's (<c>GET audit/saves</c>) and a record's history's.
/// </summary>
/// <param name="Matching">Saves that match the filters.</param>
/// <param name="Events">Events that match the filters: about the CSV's rows.</param>
/// <param name="Total">Saves in the whole log, whatever the filters.</param>
/// <param name="FirstAt">When the oldest event in the log was saved.</param>
/// <param name="Next">Ask with <c>before</c> set to this for the next page; null on the last.</param>
public sealed record AuditSavesResponse(
    IReadOnlyList<AuditSaveResponse> Saves,
    int Matching,
    int Events,
    int Total,
    DateTime? FirstAt,
    DateTime? Next,
    IReadOnlyList<AuditRecordRefResponse> Records,
    IReadOnlyList<AuditAccountRefResponse> Accounts);

/// <summary>How many saves of a record's history are about one kind of thing.</summary>
public sealed record HistoryKindCountResponse(HistoryKind Kind, int Saves);

/// <summary>Someone in a record's history: an account (by its name now, or as recorded), or VITALS when <see cref="UserId"/> is null.</summary>
public sealed record HistoryPersonResponse(Guid? UserId, string Name, string? UserName);

/// <summary>
/// A system's or component's history (the audit history spec, 3.1): its own events and those of everything under it
/// (components, archived ones too; knowledge entries; attachments; links from it and to it; reviews; secret values set,
/// cleared and viewed; exports), grouped by save, newest first, a page at a time.
/// </summary>
/// <param name="Total">Saves in the whole history, whatever the filters.</param>
/// <param name="FirstAt">When its oldest event was saved.</param>
/// <param name="Kinds">Each kind with how many saves of the whole history are about it.</param>
/// <param name="Components">Its components (and theirs) now, archived ones too.</param>
/// <param name="ArchivedComponents">Of those, how many are archived.</param>
/// <param name="People">Everyone who made a save in the whole history, by name.</param>
/// <param name="Matching">Saves that match the filters.</param>
/// <param name="Next">Ask with <c>before</c> set to this for the next page; null on the last.</param>
public sealed record RecordHistoryResponse(
    Guid RecordId,
    RecordKind Kind,
    string Name,
    int Total,
    DateTime? FirstAt,
    IReadOnlyList<HistoryKindCountResponse> Kinds,
    int Components,
    int ArchivedComponents,
    IReadOnlyList<HistoryPersonResponse> People,
    IReadOnlyList<AuditSaveResponse> Saves,
    int Matching,
    DateTime? Next,
    IReadOnlyList<AuditRecordRefResponse> Records,
    IReadOnlyList<AuditAccountRefResponse> Accounts);

/// <summary>
/// How long sign-in activity is kept (the audit history spec, 3.4; choice 8), and what keeping it for <see cref="Days"/>
/// would remove: the Settings page's estimate before a shorter period is saved.
/// </summary>
/// <param name="Days">The period asked about.</param>
/// <param name="KeptDays">The period saved now.</param>
/// <param name="Before">The cut-off keeping <see cref="Days"/> would use now: sign-in activity saved before it goes.</param>
/// <param name="Removes">How many sign-in events are older than <see cref="Before"/>.</param>
/// <param name="FirstAt">When the oldest event in the log was saved.</param>
/// <param name="RunsAt">When the daily clean-up runs, in the server's time zone.</param>
public sealed record AuditRetentionResponse(int Days, int KeptDays, DateTime Before, int Removes, DateTime? FirstAt, TimeOnly RunsAt);
