using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data.Entities;
using Vitals.Data.Records;

namespace Vitals.Data.Audit;

/// <summary>
/// Filters for the audit log (<c>GET audit</c>). Every filter is optional. <see cref="EntityType"/> and
/// <see cref="Action"/> are names, matched ignoring case; <see cref="UserId"/> is the acting user; <see cref="From"/> is
/// inclusive and <see cref="To"/> exclusive, both UTC.
/// </summary>
public sealed record AuditQuery(
    int Page = 1,
    int PageSize = 25,
    string? EntityType = null,
    string? EntityId = null,
    Guid? RecordId = null,
    Guid? UserId = null,
    string? Action = null,
    DateTime? From = null,
    DateTime? To = null);

/// <summary>An audit event as readers see it: <see cref="Changes"/> is the event's JSON (see <see cref="AuditEventEntity.Changes"/>).</summary>
public sealed record AuditEventDetails(
    Guid Id,
    DateTime At,
    Guid? UserId,
    string UserName,
    string EntityType,
    string EntityId,
    Guid? RecordId,
    AuditAction Action,
    JsonObject Changes);

/// <summary>
/// Reads the audit log (spec 4.8): a record's own events, and the whole log filtered, newest first and one page at a
/// time. Changes are kept for good; sign-in activity only for the period Settings keeps it (sub-project 7).
/// </summary>
public sealed class AuditService(VitalsDbContext db)
{
    public const int MaxPageSize = 200;

    /// <summary>The entity type names audit events use, and the audit log can be filtered by.</summary>
    public static IReadOnlyList<string> EntityTypes { get; } =
    [
        AuditEntityTypes.System, AuditEntityTypes.Component, AuditEntityTypes.Template, AuditEntityTypes.TemplateVersion, AuditEntityTypes.TemplateDraft,
        AuditEntityTypes.KnowledgeEntry, AuditEntityTypes.Review, AuditEntityTypes.Link, AuditEntityTypes.Attachment,
        AuditEntityTypes.SecretValue, AuditEntityTypes.LookupValue, AuditEntityTypes.Setting, AuditEntityTypes.User,
        AuditEntityTypes.UserRole, AuditEntityTypes.BulkExport, AuditEntityTypes.ReminderAcknowledgement, AuditEntityTypes.SignIn, AuditEntityTypes.AuditLog,
    ];

    /// <summary>The events of one system or component (archived or not), newest first.</summary>
    public async Task<OperationResult<PagedResult<AuditEventDetails>>> ListForRecordAsync(Guid recordId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        if (!await db.Records.AnyAsync(r => r.Id == recordId, cancellationToken))
        {
            return OperationResult<PagedResult<AuditEventDetails>>.NotFound("This system or component does not exist.");
        }

        return await SearchAsync(new AuditQuery(page, pageSize, RecordId: recordId), cancellationToken);
    }

    /// <summary>The events that match every filter in <paramref name="query"/>, newest first.</summary>
    public Task<OperationResult<PagedResult<AuditEventDetails>>> SearchAsync(AuditQuery query, CancellationToken cancellationToken = default) =>
        SearchAsync(query, null, cancellationToken);

    /// <summary>
    /// The events that match every filter in <paramref name="query"/> and <paramref name="refine"/> (the Audit log's own
    /// filters, sub-project 7), newest first.
    /// </summary>
    public async Task<OperationResult<PagedResult<AuditEventDetails>>> SearchAsync(
        AuditQuery query,
        Func<IQueryable<AuditEventEntity>, Task<IQueryable<AuditEventEntity>>>? refine,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var errors = new List<FieldError>();
        if (query.Page < 1)
        {
            errors.Add(new FieldError("page", "Use a page number of 1 or more."));
        }

        if (query.PageSize is < 1 or > MaxPageSize)
        {
            errors.Add(new FieldError("pageSize", $"Use a page size from 1 to {MaxPageSize}."));
        }

        string? entityType = null;
        if (!string.IsNullOrWhiteSpace(query.EntityType))
        {
            entityType = EntityTypes.FirstOrDefault(t => t.Equals(query.EntityType.Trim(), StringComparison.OrdinalIgnoreCase));
            if (entityType is null)
            {
                errors.Add(new FieldError("entityType", $"Use one of: {string.Join(", ", EntityTypes)}."));
            }
        }

        AuditAction? action = null;
        if (!string.IsNullOrWhiteSpace(query.Action))
        {
            var name = Enum.GetNames<AuditAction>().FirstOrDefault(n => n.Equals(query.Action.Trim(), StringComparison.OrdinalIgnoreCase));
            if (name is null)
            {
                errors.Add(new FieldError("action", $"Use one of: {string.Join(", ", Enum.GetNames<AuditAction>().Select(JsonNamingPolicy.CamelCase.ConvertName))}."));
            }
            else
            {
                action = Enum.Parse<AuditAction>(name);
            }
        }

        var from = Utc(query.From);
        var to = Utc(query.To);
        if (from is not null && to is not null && from >= to)
        {
            errors.Add(new FieldError("to", "Use a time after the start time."));
        }

        if (errors.Count > 0)
        {
            return OperationResult<PagedResult<AuditEventDetails>>.Invalid(errors);
        }

        var events = db.AuditEvents.AsNoTracking();
        if (entityType is not null)
        {
            events = events.Where(e => e.EntityType == entityType);
        }

        if (!string.IsNullOrWhiteSpace(query.EntityId))
        {
            // Guids are stored in their lower-case form; anything else (a setting key, a composite key) exactly.
            var entityId = Guid.TryParse(query.EntityId.Trim(), out var guid) ? guid.ToString() : query.EntityId.Trim();
            events = events.Where(e => e.EntityId == entityId);
        }

        if (query.RecordId is { } recordId)
        {
            events = events.Where(e => e.RecordId == recordId);
        }

        if (query.UserId is { } userId)
        {
            events = events.Where(e => e.UserId == userId);
        }

        if (action is { } wanted)
        {
            events = events.Where(e => e.Action == wanted);
        }

        if (from is { } start)
        {
            events = events.Where(e => e.At >= start);
        }

        if (to is { } end)
        {
            events = events.Where(e => e.At < end);
        }

        if (refine is not null)
        {
            events = await refine(events);
        }

        var total = await events.CountAsync(cancellationToken);
        var page = await events
            .OrderByDescending(e => e.At)
            .ThenByDescending(e => e.Id)
            .Skip((int)Math.Min((long)(query.Page - 1) * query.PageSize, int.MaxValue))
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);
        return OperationResult<PagedResult<AuditEventDetails>>.Ok(new PagedResult<AuditEventDetails>(page.Select(ToDetails).ToList(), total, query.Page, query.PageSize));
    }

    private static DateTime? Utc(DateTime? value) => value switch
    {
        null => null,
        { Kind: DateTimeKind.Local } local => local.ToUniversalTime(),
        { } other => DateTime.SpecifyKind(other, DateTimeKind.Utc),
    };

    private static AuditEventDetails ToDetails(AuditEventEntity e) =>
        new(e.Id, e.At, e.UserId, e.UserName, e.EntityType, e.EntityId, e.RecordId, e.Action, Parse(e.Changes));

    private static JsonObject Parse(string changes)
    {
        try
        {
            return JsonNode.Parse(changes) as JsonObject ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
