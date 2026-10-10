using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vitals.Core.Fields;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Entities;

namespace Vitals.Api.Audit;

/// <summary>Who did something when no account did: VITALS on its own, or nobody signed in with a name no account has.</summary>
public enum AuditWho
{
    /// <summary>VITALS (automatic): startup, seeding, the daily clean-up.</summary>
    Automatic,

    /// <summary>No account (unknown names): a user name nobody has, a Microsoft sign-in that matched no account.</summary>
    NoAccount,
}

/// <summary>
/// The Audit log's filters (the audit history spec, 3.2): area, actions, person (an account, VITALS, or nobody), dates,
/// and a text that matches the name of what changed (a record's, a template's, an account's name, user name or email,
/// a lookup value, a setting) and the email or user name in sign-in activity. Every filter is optional; they all apply.
/// </summary>
public sealed record AuditLogFilter
{
    public const int MaxTextLength = 200;

    public AuditArea? Area { get; init; }

    public IReadOnlyList<AuditAction> Actions { get; init; } = [];

    public Guid? UserId { get; init; }

    /// <summary>Who acted, by user name, as the screens' addresses say it (<c>person=dwhitfield</c>): an account nobody has matches nothing.</summary>
    public string? UserName { get; init; }

    public AuditWho? Who { get; init; }

    public string? Text { get; init; }

    /// <summary>Inclusive, UTC.</summary>
    public DateTime? From { get; init; }

    /// <summary>Exclusive, UTC.</summary>
    public DateTime? To { get; init; }

    /// <summary>The filters from a request's query, or what is wrong with them, by parameter.</summary>
    public static OperationResult<AuditLogFilter> Parse(string? area, IReadOnlyList<string>? action, Guid? userId, string? who, string? q, DateTime? from, DateTime? to)
    {
        var errors = new List<FieldError>();
        AuditArea? parsedArea = null;
        if (!string.IsNullOrWhiteSpace(area))
        {
            parsedArea = Named<AuditArea>(area);
            if (parsedArea is null)
            {
                errors.Add(new FieldError("area", $"Use one of: {Names<AuditArea>()}."));
            }
        }

        var actions = new List<AuditAction>();
        foreach (var name in (action ?? []).SelectMany(a => a.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)))
        {
            if (Named<AuditAction>(name) is { } parsed)
            {
                actions.Add(parsed);
            }
            else
            {
                errors.Add(new FieldError("action", $"Use one of: {Names<AuditAction>()}."));
                break;
            }
        }

        AuditWho? parsedWho = null;
        if (!string.IsNullOrWhiteSpace(who))
        {
            parsedWho = Named<AuditWho>(who);
            if (parsedWho is null)
            {
                errors.Add(new FieldError("who", $"Use one of: {Names<AuditWho>()}."));
            }
        }

        var text = q?.Trim();
        if (text is { Length: > MaxTextLength })
        {
            errors.Add(new FieldError("q", $"Use at most {MaxTextLength} characters."));
        }

        var start = Utc(from);
        var end = Utc(to);
        if (start is not null && end is not null && start >= end)
        {
            errors.Add(new FieldError("to", "Use a time after the start time."));
        }

        return errors.Count > 0
            ? OperationResult<AuditLogFilter>.Invalid(errors)
            : OperationResult<AuditLogFilter>.Ok(new AuditLogFilter
            {
                Area = parsedArea,
                Actions = actions.Distinct().ToList(),
                UserId = userId,
                Who = parsedWho,
                Text = string.IsNullOrEmpty(text) ? null : text,
                From = start,
                To = end,
            });
    }

    /// <summary>The events that match every filter.</summary>
    public async Task<IQueryable<AuditEventEntity>> ApplyAsync(IQueryable<AuditEventEntity> events, VitalsDbContext db, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(db);
        if (Area is { } area)
        {
            events = events.Where(AuditAreas.Filter(area));
        }

        if (Actions.Count > 0)
        {
            var e = Expression.Parameter(typeof(AuditEventEntity), "e");
            // As the compiler writes e.Action == AuditAction.X, so the column's conversion to text applies.
            var any = Actions
                .Select(a => (Expression)Expression.Equal(Expression.Convert(Expression.Property(e, nameof(AuditEventEntity.Action)), typeof(int)), Expression.Constant((int)a)))
                .Aggregate(Expression.OrElse);
            events = events.Where(Expression.Lambda<Func<AuditEventEntity, bool>>(any, e));
        }

        if (UserId is { } userId)
        {
            events = events.Where(e => e.UserId == userId);
        }

        if (!string.IsNullOrWhiteSpace(UserName))
        {
            var normalized = UserName.Trim().ToUpperInvariant();
            var account = await db.Users.AsNoTracking().Where(u => u.NormalizedUserName == normalized).Select(u => (Guid?)u.Id).SingleOrDefaultAsync(cancellationToken) ?? Guid.Empty;
            events = events.Where(e => e.UserId == account);
        }

        events = Who switch
        {
            AuditWho.Automatic => events.Where(e => e.UserId == null && e.EntityType != AuditEntityTypes.SignIn),
            AuditWho.NoAccount => events.Where(e => e.UserId == null && e.EntityType == AuditEntityTypes.SignIn),
            _ => events,
        };

        if (From is { } start)
        {
            events = events.Where(e => e.At >= start);
        }

        if (To is { } end)
        {
            events = events.Where(e => e.At < end);
        }

        return Text is { } text ? events.Where(await TextAsync(db, text, cancellationToken)) : events;
    }

    /// <summary>What the text matches: the names of what changed (as they are now), and what sign-in activity recorded.</summary>
    private static async Task<Expression<Func<AuditEventEntity, bool>>> TextAsync(VitalsDbContext db, string text, CancellationToken cancellationToken)
    {
        bool Has(string? value) => value?.Contains(text, StringComparison.OrdinalIgnoreCase) == true;

        var records = (await db.Records.AsNoTracking().Select(r => new { r.Id, r.Name }).ToListAsync(cancellationToken))
            .Where(r => Has(r.Name)).Select(r => (Guid?)r.Id).ToList();
        var templates = (await db.Templates.AsNoTracking().Select(t => new { t.Id, t.Name }).ToListAsync(cancellationToken))
            .Where(t => Has(t.Name)).Select(t => t.Id).ToList();
        var templateIds = templates.Select(t => t.ToString()).ToList();
        var versionIds = (await db.TemplateVersions.AsNoTracking().Where(v => templates.Contains(v.TemplateId)).Select(v => new { v.TemplateId, v.Version }).ToListAsync(cancellationToken))
            .Select(v => $"{v.TemplateId}/{v.Version}").ToList();
        var accounts = (await db.Users.AsNoTracking().Select(u => new { u.Id, u.DisplayName, u.UserName, u.Email }).ToListAsync(cancellationToken))
            .Where(u => Has(u.DisplayName) || Has(u.UserName) || Has(u.Email)).Select(u => u.Id).ToList();
        var accountIds = accounts.Select(a => a.ToString()).ToList();
        var roles = await db.Roles.AsNoTracking().Select(r => r.Id).ToListAsync(cancellationToken);
        var accountRoleIds = accounts.SelectMany(a => roles.Select(r => $"{a}/{r}")).ToList();
        var lookups = (await db.LookupValues.AsNoTracking().Select(l => new { l.Id, l.Code, l.Label }).ToListAsync(cancellationToken))
            .Where(l => Has(l.Code) || Has(l.Label)).Select(l => l.Id.ToString()).ToList();
        var settings = AuditWords.SettingNames.Where(s => Has(s.Key) || Has(s.Value)).Select(s => s.Key).ToList();
        var lowered = text.ToLowerInvariant();
        return e => (e.RecordId != null && records.Contains(e.RecordId))
            || ((e.EntityType == AuditEntityTypes.Template || e.EntityType == AuditEntityTypes.TemplateDraft) && templateIds.Contains(e.EntityId))
            || (e.EntityType == AuditEntityTypes.TemplateVersion && versionIds.Contains(e.EntityId))
            || (e.EntityType == AuditEntityTypes.User && accountIds.Contains(e.EntityId))
            || (e.EntityType == AuditEntityTypes.UserRole && accountRoleIds.Contains(e.EntityId))
            || (e.EntityType == AuditEntityTypes.LookupValue && lookups.Contains(e.EntityId))
            || (e.EntityType == AuditEntityTypes.Setting && settings.Contains(e.EntityId))
            || ((e.Action == AuditAction.SignIn || e.Action == AuditAction.SignOut || e.Action == AuditAction.WrongPassword || e.Action == AuditAction.Lockout
                || e.Action == AuditAction.SignInRefused) && e.Changes.ToLower().Contains(lowered));
    }

    private static T? Named<T>(string name)
        where T : struct, Enum =>
        Enum.GetNames<T>().FirstOrDefault(n => n.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase)) is { } found ? Enum.Parse<T>(found) : null;

    private static string Names<T>()
        where T : struct, Enum => string.Join(", ", Enum.GetNames<T>().Select(JsonNamingPolicy.CamelCase.ConvertName));

    private static DateTime? Utc(DateTime? value) => value switch
    {
        null => null,
        { Kind: DateTimeKind.Local } local => local.ToUniversalTime(),
        { } other => DateTime.SpecifyKind(other, DateTimeKind.Utc),
    };
}
