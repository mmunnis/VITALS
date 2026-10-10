using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vitals.Api.Contracts;
using Vitals.Core.Fields;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Entities;
using Vitals.Data.Records;

namespace Vitals.Api.Audit;

/// <summary>
/// A system's or component's history (the audit history spec, 3.1; choices 2 and 4): the record's own events and those
/// of everything under it, grouped by save, newest first, filtered by kind, person and dates, a page at a time, with how
/// many saves each kind has. A system covers its components (and theirs, archived ones too); a component covers its own
/// components. Links count from the record and to it: a link's events name the record it points at, so the links that
/// pointed at it are found even after they were removed. Events have no foreign keys, so what was deleted keeps its
/// events.
/// </summary>
public sealed class RecordHistory(VitalsDbContext db, AuditNames names)
{
    public const string NotFoundMessage = "This system or component does not exist.";

    private static readonly string[] OwnTypes = [AuditEntityTypes.System, AuditEntityTypes.Component, AuditEntityTypes.ReminderAcknowledgement];

    public async Task<OperationResult<RecordHistoryResponse>> GetAsync(
        Guid recordId,
        IReadOnlyList<string>? kind,
        Guid? userId,
        string? userName,
        string? who,
        DateTime? from,
        DateTime? to,
        DateTime? before,
        int take,
        CancellationToken cancellationToken = default)
    {
        var errors = new List<FieldError>();
        var kinds = new List<HistoryKind>();
        foreach (var name in (kind ?? []).SelectMany(k => k.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)))
        {
            if (Enum.GetNames<HistoryKind>().FirstOrDefault(n => n.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } found)
            {
                kinds.Add(Enum.Parse<HistoryKind>(found));
            }
            else
            {
                errors.Add(new FieldError("kind", $"Use one of: {string.Join(", ", Enum.GetNames<HistoryKind>().Select(JsonNamingPolicy.CamelCase.ConvertName))}."));
                break;
            }
        }

        if (take is < 1 or > AuditSaves.MaxTake)
        {
            errors.Add(new FieldError("take", $"Use a number from 1 to {AuditSaves.MaxTake}."));
        }

        var filter = AuditLogFilter.Parse(null, null, userId, who, null, from, to);
        errors.AddRange(filter.Errors);
        if (errors.Count > 0)
        {
            return OperationResult<RecordHistoryResponse>.Invalid(errors);
        }

        var record = await db.Records.AsNoTracking().Where(r => r.Id == recordId).Select(r => new { r.Id, r.Name, IsSystem = r is SystemRecord }).SingleOrDefaultAsync(cancellationToken);
        if (record is null)
        {
            return OperationResult<RecordHistoryResponse>.NotFound(NotFoundMessage);
        }

        // Everything under it: a system's components (and theirs), or a component's own.
        var components = record.IsSystem
            ? await db.Records.OfType<ComponentRecord>().AsNoTracking().Where(c => c.SystemId == recordId).Select(c => new { c.Id, c.IsArchived }).ToListAsync(cancellationToken)
            : await db.Records.OfType<ComponentRecord>().AsNoTracking().Where(c => c.ParentComponentId == recordId).Select(c => new { c.Id, c.IsArchived }).ToListAsync(cancellationToken);
        var scope = components.Select(c => c.Id).Append(recordId).ToList();

        // The links that pointed at it (or at what is under it), from the events that made or removed them.
        var e = Expression.Parameter(typeof(AuditEventEntity), "e");
        var mentions = scope
            .Select(id => (Expression)Expression.Call(
                Expression.Property(e, nameof(AuditEventEntity.Changes)),
                typeof(string).GetMethod(nameof(string.Contains), [typeof(string)])!,
                Expression.Constant(id.ToString())))
            .Aggregate(Expression.OrElse);
        var incoming = await db.AuditEvents.AsNoTracking()
            .Where(e => e.EntityType == AuditEntityTypes.Link)
            .Where(Expression.Lambda<Func<AuditEventEntity, bool>>(mentions, e))
            .Select(e => e.EntityId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var history = db.AuditEvents.AsNoTracking()
            .Where(e => (e.RecordId != null && scope.Contains(e.RecordId.Value)) || (e.EntityType == AuditEntityTypes.Link && incoming.Contains(e.EntityId)));
        var filtered = await (filter.Value! with { UserName = userName }).ApplyAsync(kinds.Count > 0 ? history.Where(Of(kinds, recordId)) : history, db, cancellationToken);

        var (saves, next) = await AuditSaves.PageAsync(filtered, before, take, cancellationToken);
        var named = await names.ReadAsync([.. saves.SelectMany(s => s)], saves.Select(s => s[0].UserId), cancellationToken);
        var counts = new List<HistoryKindCountResponse>();
        foreach (var each in Enum.GetValues<HistoryKind>())
        {
            counts.Add(new HistoryKindCountResponse(each, await AuditSaves.CountAsync(history.Where(Of([each], recordId)), cancellationToken)));
        }

        var people = await PeopleAsync(history, cancellationToken);
        return OperationResult<RecordHistoryResponse>.Ok(new RecordHistoryResponse(
            record.Id,
            record.IsSystem ? RecordKind.System : RecordKind.Component,
            record.Name,
            await AuditSaves.CountAsync(history, cancellationToken),
            await history.MinAsync(e => (DateTime?)e.At, cancellationToken),
            counts,
            components.Count,
            components.Count(c => c.IsArchived),
            people,
            [.. saves.Select(s => new AuditSaveResponse(s[0].At, s[0].UserId, s[0].UserName, [.. s.Select(x => named.Event(x, KindOf(x, recordId)))]))],
            await AuditSaves.CountAsync(filtered, cancellationToken),
            next,
            named.Records,
            named.Accounts));
    }

    /// <summary>What an event in the history of <paramref name="recordId"/> is about.</summary>
    public static HistoryKind KindOf(AuditEventEntity e, Guid recordId) => e.Action == AuditAction.Export
        ? HistoryKind.Exports
        : e.EntityType switch
        {
            AuditEntityTypes.KnowledgeEntry => HistoryKind.Knowledge,
            AuditEntityTypes.Attachment => HistoryKind.Attachments,
            AuditEntityTypes.Link => HistoryKind.Links,
            AuditEntityTypes.Review => HistoryKind.Reviews,
            AuditEntityTypes.SecretValue => HistoryKind.Secrets,
            _ => e.RecordId == recordId ? HistoryKind.Record : HistoryKind.Components,
        };

    /// <summary><see cref="KindOf"/> for a query: the events about any of <paramref name="kinds"/>.</summary>
    private static Expression<Func<AuditEventEntity, bool>> Of(IReadOnlyList<HistoryKind> kinds, Guid recordId)
    {
        Expression<Func<AuditEventEntity, bool>> Kind(HistoryKind kind) => kind switch
        {
            HistoryKind.Record => e => e.Action != AuditAction.Export && OwnTypes.Contains(e.EntityType) && e.RecordId == recordId,
            HistoryKind.Components => e => e.Action != AuditAction.Export && OwnTypes.Contains(e.EntityType) && e.RecordId != recordId,
            HistoryKind.Knowledge => e => e.Action != AuditAction.Export && e.EntityType == AuditEntityTypes.KnowledgeEntry,
            HistoryKind.Attachments => e => e.Action != AuditAction.Export && e.EntityType == AuditEntityTypes.Attachment,
            HistoryKind.Links => e => e.Action != AuditAction.Export && e.EntityType == AuditEntityTypes.Link,
            HistoryKind.Reviews => e => e.Action != AuditAction.Export && e.EntityType == AuditEntityTypes.Review,
            HistoryKind.Secrets => e => e.Action != AuditAction.Export && e.EntityType == AuditEntityTypes.SecretValue,
            _ => e => e.Action == AuditAction.Export,
        };

        var e = Expression.Parameter(typeof(AuditEventEntity), "e");
        var any = kinds.Distinct().Select(Kind).Select(lambda => new Swap(lambda.Parameters[0], e).Visit(lambda.Body)!).Aggregate(Expression.OrElse);
        return Expression.Lambda<Func<AuditEventEntity, bool>>(any, e);
    }

    /// <summary>Everyone who made a save in the history: accounts by their name now, VITALS for what it did on its own.</summary>
    private async Task<IReadOnlyList<HistoryPersonResponse>> PeopleAsync(IQueryable<AuditEventEntity> history, CancellationToken cancellationToken)
    {
        var authors = await history.Select(e => new { e.UserId, e.UserName }).Distinct().ToListAsync(cancellationToken);
        var ids = authors.Select(a => a.UserId).OfType<Guid>().ToHashSet();
        var accounts = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => (u.DisplayName, u.UserName), cancellationToken);
        return authors
            .GroupBy(a => a.UserId)
            .Select(g => g.Key is { } id && accounts.TryGetValue(id, out var account)
                ? new HistoryPersonResponse(id, account.DisplayName, account.UserName)
                : new HistoryPersonResponse(g.Key, g.Key is null ? "VITALS" : g.First().UserName, null))
            .OrderBy(p => p.UserId is null ? 1 : 0)
            .ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>Puts one lambda's parameter in place of another's, so filters can be joined with OR.</summary>
    private sealed class Swap(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : base.VisitParameter(node);
    }
}
