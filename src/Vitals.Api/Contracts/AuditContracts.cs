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
