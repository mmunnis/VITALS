using Microsoft.AspNetCore.Mvc;
using Vitals.Api.Audit;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Records;

namespace Vitals.Api.Endpoints;

/// <summary>
/// The audit log (spec 4.8, 5; the audit history spec, 3.5), newest first: a record's own events for every reader, and
/// the whole log for administrators, as events or grouped by save, filtered by area, action, person, dates and text.
/// </summary>
public static class AuditEndpoints
{
    public const string ListRecordAuditName = "ListRecordAudit";
    public const string SearchAuditName = "SearchAudit";
    public const string ListAuditSavesName = "ListAuditSaves";
    public const string GetRecordHistoryName = "GetRecordHistory";
    public const string ExportAuditCsvName = "ExportAuditCsv";

    /// <summary>What the Audit log's own filters are, for the endpoints that take them.</summary>
    public const string FiltersDescription =
        " Filters: area (records, templates, users, lookups, settings, signIn, exports), action (one or more, repeated or comma-separated), userId or userName (who acted), "
        + "who (automatic: VITALS on its own; noAccount: a user name nobody has, or a Microsoft sign-in that matched no account), "
        + "q (the name of what changed: a record, template, account (name, user name or email), lookup value or setting; and the email or user name in sign-in activity), "
        + "from (inclusive) and to (exclusive), in UTC.";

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

        api.MapGet("/records/{recordId:guid}/history", async (
                    Guid recordId,
                    RecordHistory history,
                    CancellationToken cancellationToken,
                    [FromQuery] string[]? kind = null,
                    Guid? userId = null,
                    string? userName = null,
                    string? who = null,
                    DateTime? from = null,
                    DateTime? to = null,
                    DateTime? before = null,
                    int take = AuditSaves.DefaultTake) =>
                ApiResults.Ok(await history.GetAsync(recordId, kind, userId, userName, who, from, to, Utc(before), take, cancellationToken)))
            .WithTags("Audit")
            .Produces<RecordHistoryResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName(GetRecordHistoryName)
            .WithDescription(ChangesDescription)
            .WithSummary("A system's or component's history for everyone who can read it: its own events and those of everything under it (components, archived ones too; knowledge entries; attachments; links from it and to it; reviews; secret values set, cleared and viewed, never the values; exports), grouped by save, newest first, a page at a time (take, at most 100; before: the page's next). Filters: kind (record, components, knowledge, attachments, links, reviews, secrets, exports; one or more), userId or userName (who acted), who (automatic: VITALS on its own), from (inclusive) and to (exclusive), in UTC. With how many saves each kind has, and who made them.");

        api.MapGet("/audit", async (
                    AuditService audit,
                    VitalsDbContext db,
                    CancellationToken cancellationToken,
                    int page = 1,
                    int pageSize = 25,
                    string? entityType = null,
                    string? entityId = null,
                    Guid? recordId = null,
                    Guid? userId = null,
                    string? action = null,
                    DateTime? from = null,
                    DateTime? to = null,
                    string? area = null,
                    string? who = null,
                    string? q = null) =>
                {
                    var filter = AuditLogFilter.Parse(area, null, null, who, q, null, null);
                    if (!filter.IsOk)
                    {
                        return ApiResults.Problem(filter);
                    }

                    return ApiResults.Ok(
                        await audit.SearchAsync(new AuditQuery(page, pageSize, entityType, entityId, recordId, userId, action, from, to), events => filter.Value.ApplyAsync(events, db, cancellationToken), cancellationToken),
                        AuditEventResponse.Page);
                })
            .WithTags("Audit")
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<PagedResult<AuditEventResponse>>()
            .ProducesValidationProblem()
            .WithName(SearchAuditName)
            .WithDescription(ChangesDescription)
            .WithSummary("The whole audit log, newest first. Filters: entityType (System, Component, Template, TemplateVersion, TemplateDraft, KnowledgeEntry, Review, Link, Attachment, SecretValue, LookupValue, Setting, User, UserRole, BulkExport, ReminderAcknowledgement, SignIn, AuditLog), entityId, recordId, userId (who acted), action (create, update, delete, reveal, review, upgradeTemplate, archive, restore, passwordReset, export, publish, link, unlink, signIn, signInRefused, signOut, wrongPassword, lockout, prune), from (inclusive) and to (exclusive), in UTC; and the Audit log's area, who and q.");

        api.MapGet("/audit/saves", async (
                    AuditLog log,
                    CancellationToken cancellationToken,
                    string? area = null,
                    [FromQuery] string[]? action = null,
                    Guid? userId = null,
                    string? userName = null,
                    string? who = null,
                    string? q = null,
                    DateTime? from = null,
                    DateTime? to = null,
                    DateTime? before = null,
                    int take = AuditSaves.DefaultTake) =>
                {
                    var filter = AuditLogFilter.Parse(area, action, userId, who, q, from, to);
                    return filter.IsOk
                        ? ApiResults.Ok(await log.SavesAsync(filter.Value with { UserName = userName }, Utc(before), take, cancellationToken))
                        : ApiResults.Problem(filter);
                })
            .WithTags("Audit")
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<AuditSavesResponse>()
            .ProducesValidationProblem()
            .WithName(ListAuditSavesName)
            .WithDescription(ChangesDescription + FiltersDescription)
            .WithSummary("The Audit log: every audited event grouped by save (one person, one moment), newest first, a page at a time (take, at most 100; before: the page's next), with what each was about by name and the fields it changed by their labels from the template version in force.");

        api.MapGet("/audit/retention", async (AuditLog log, CancellationToken cancellationToken, int? days = null) =>
                ApiResults.Ok(await log.RetentionAsync(days, cancellationToken)))
            .WithTags("Audit")
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<AuditRetentionResponse>()
            .ProducesValidationProblem()
            .WithName("GetAuditRetention")
            .WithSummary("How long sign-in activity is kept (Settings' \"Keep sign-in activity for\"), and how many sign-in events keeping it for days (30 to 3,650; the saved period unless given) would remove now: what the next daily clean-up would remove after a save. Changes are kept for good.");

        api.MapGet("/audit/export.csv", async (
                    HttpContext context,
                    AuditCsv csv,
                    string? area = null,
                    [FromQuery] string[]? action = null,
                    Guid? userId = null,
                    string? userName = null,
                    string? who = null,
                    string? q = null,
                    DateTime? from = null,
                    DateTime? to = null) =>
                {
                    var filter = AuditLogFilter.Parse(area, action, userId, who, q, from, to);
                    if (!filter.IsOk)
                    {
                        return ApiResults.Problem(filter);
                    }

                    await csv.WriteAsync(context.Response, filter.Value with { UserName = userName }, context.RequestAborted);
                    return Results.Empty;
                })
            .WithTags("Audit")
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<Stream>(StatusCodes.Status200OK, "text/csv")
            .ProducesValidationProblem()
            .WithName(ExportAuditCsvName)
            .WithDescription("The columns are When (UTC), Who, Area, Action, What, Field, Old and New: one row per changed field, or one per event for sign-in activity and other actions. Secrets stay redacted. A cell that starts with =, +, -, @, a tab or a carriage return starts with an apostrophe, so a spreadsheet doesn't run it." + FiltersDescription)
            .WithSummary("Downloads every event the Audit log's filters match as CSV, newest first. It streams, with no row limit, and once its last row is written the download is logged as an Export.");

        return api;
    }

    /// <summary>A time from the query as UTC: one without a zone is read as UTC.</summary>
    private static DateTime? Utc(DateTime? value) => value switch
    {
        null => null,
        { Kind: DateTimeKind.Local } local => local.ToUniversalTime(),
        { } other => DateTime.SpecifyKind(other, DateTimeKind.Utc),
    };
}
