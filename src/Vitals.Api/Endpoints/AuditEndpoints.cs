using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Data.Audit;
using Vitals.Data.Records;

namespace Vitals.Api.Endpoints;

/// <summary>
/// The audit log (spec 4.8, 5), newest first: a record's history for every reader, and the whole log, filtered, for
/// administrators. The history view arrives with sub-project 6.
/// </summary>
public static class AuditEndpoints
{
    public const string ListRecordAuditName = "ListRecordAudit";
    public const string SearchAuditName = "SearchAudit";

    /// <summary>What <c>changes</c> holds, for both audit endpoints.</summary>
    public const string ChangesDescription =
        "Each event's changes object depends on what happened. "
        + "A create or update lists each changed property with its old and new values: { \"name\": { \"old\": \"A\", \"new\": \"B\" } } (a create has only new, a delete only old). "
        + "A password or a secret value is never recorded: its entry is {redacted:true}. "
        + "A record's document changes list only the field keys whose values changed, as document: { values: { fieldKey: { old, new } }, extraFields: { old, new }, extraSections: { old, new } } (only the parts that changed). "
        + "A reveal of a secret value records fieldKey, itemId and name (never the value).";

    public static RouteGroupBuilder MapAuditEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/records/{recordId:guid}/audit", async (Guid recordId, AuditService audit, CancellationToken cancellationToken, int page = 1, int pageSize = 25) =>
                ApiResults.Ok(await audit.ListForRecordAsync(recordId, page, pageSize, cancellationToken), AuditEventResponse.Page))
            .WithTags("Audit")
            .Produces<PagedResult<AuditEventResponse>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName(ListRecordAuditName)
            .WithDescription(ChangesDescription)
            .WithSummary("A system's or component's history, newest first: its own changes and those of its knowledge entries, reviews, outgoing links, attachments and secret values (never the values).");

        api.MapGet("/audit", async (
                    AuditService audit,
                    CancellationToken cancellationToken,
                    int page = 1,
                    int pageSize = 25,
                    string? entityType = null,
                    string? entityId = null,
                    Guid? recordId = null,
                    Guid? userId = null,
                    string? action = null,
                    DateTime? from = null,
                    DateTime? to = null) =>
                ApiResults.Ok(
                    await audit.SearchAsync(new AuditQuery(page, pageSize, entityType, entityId, recordId, userId, action, from, to), cancellationToken),
                    AuditEventResponse.Page))
            .WithTags("Audit")
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<PagedResult<AuditEventResponse>>()
            .ProducesValidationProblem()
            .WithName(SearchAuditName)
            .WithDescription(ChangesDescription)
            .WithSummary("The whole audit log, newest first. Filters: entityType (System, Component, Template, TemplateVersion, TemplateDraft, KnowledgeEntry, Review, Link, Attachment, SecretValue, LookupValue, Setting, User, UserRole, BulkExport, ReminderAcknowledgement, SignIn), entityId, recordId, userId (who acted), action (create, update, delete, reveal, review, upgradeTemplate, archive, restore, passwordReset, export, publish, link, unlink, signIn, signInRefused), from (inclusive) and to (exclusive), in UTC.");

        return api;
    }
}
