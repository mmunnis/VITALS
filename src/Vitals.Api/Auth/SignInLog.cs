using System.Text.Json.Nodes;
using Vitals.Data;
using Vitals.Data.Audit;
using Vitals.Data.Entities;

namespace Vitals.Api.Auth;

/// <summary>
/// Sign-in activity in the audit log (the audit history spec, 3.3): each sign-in (with Microsoft or a password; a
/// break-glass one says so), each Sign out, each wrong password, each lockout and each refused sign-in, with the
/// browser's address (after the forwarded headers, the multi-server spec) and its user agent, cut to
/// <see cref="MaxUserAgentLength"/>. Activity is recorded as the account it named (<c>User</c>, the account's id, by the
/// account), or, for a user name nobody has, as <c>SignIn</c> by <see cref="NoAccount"/>, keeping only the name's first two
/// characters and its length (choice 7: people sometimes type a password there). Each event is written from a context of
/// its own after the sign-in's own work: a failure to write it is logged as a warning, and the sign-in goes on (spec 4).
/// </summary>
public sealed class SignInLog(IServiceScopeFactory scopes, IHttpContextAccessor http, TimeProvider clock, ILogger<SignInLog> logger)
{
    /// <summary>How much of a user agent is kept.</summary>
    public const int MaxUserAgentLength = 512;

    /// <summary>Who activity that named no account is recorded as.</summary>
    public const string NoAccount = "No account";

    /// <summary>How someone signed in, in each event's <c>with</c>.</summary>
    public const string Password = "password";

    public const string Microsoft = "microsoft";

    /// <summary>How many characters of a user name nobody has are kept.</summary>
    public const int TypedKept = 2;

    /// <summary>A successful sign-in. <paramref name="more"/> adds what the method knows (the Microsoft account, break-glass).</summary>
    public Task SignedInAsync(VitalsUser user, string with, JsonObject? more = null) =>
        WriteAsync(AuditAction.SignIn, user, With(with, more));

    /// <summary>Someone chose Sign out.</summary>
    public Task SignedOutAsync(VitalsUser user) => WriteAsync(AuditAction.SignOut, user, []);

    /// <summary>A wrong password for an account: <paramref name="failures"/> in a row so far, or null for an empty one.</summary>
    public Task WrongPasswordAsync(VitalsUser user, int? failures) =>
        WriteAsync(AuditAction.WrongPassword, user, With(Password, failures is { } count ? new JsonObject { ["failures"] = count } : new JsonObject { ["empty"] = true }));

    /// <summary>A password sign-in with a user name no account has: only its first two characters and its length are kept.</summary>
    public Task UnknownNameAsync(string typed)
    {
        var name = typed.Trim();
        var kept = name[..Math.Min(TypedKept, name.Length)];
        var changes = With(Password, new JsonObject { ["typed"] = kept, ["length"] = name.Length });
        return WriteAsync(AuditAction.WrongPassword, AuditEntityTypes.SignIn, Masked(kept, name.Length), null, NoAccount, changes);
    }

    /// <summary>
    /// A wrong password locked the account out until <paramref name="until"/>, or (<paramref name="already"/>) someone
    /// tried while it was locked out.
    /// </summary>
    public Task LockedOutAsync(VitalsUser user, DateTimeOffset? until, bool already)
    {
        var details = new JsonObject { ["until"] = until?.UtcDateTime, ["failures"] = AuthSetup.MaxFailedSignIns };
        if (already)
        {
            details["already"] = true;
        }

        return WriteAsync(AuditAction.Lockout, user, With(Password, details));
    }

    /// <summary>
    /// A refused sign-in: <paramref name="details"/> says why. One that named an account is that account's; one that named
    /// none is recorded by <paramref name="nobody"/>, under <paramref name="entityId"/>.
    /// </summary>
    public Task RefusedAsync(VitalsUser? user, string with, JsonObject details, string nobody = NoAccount, string entityId = "-") =>
        user is null
            ? WriteAsync(AuditAction.SignInRefused, AuditEntityTypes.SignIn, entityId, null, nobody, With(with, details))
            : WriteAsync(AuditAction.SignInRefused, user, With(with, details));

    /// <summary>What a user name nobody has is recorded under: its first characters, then a dot for each one more.</summary>
    public static string Masked(string kept, int length) => kept + new string('•', Math.Max(0, length - kept.Length));

    private Task WriteAsync(AuditAction action, VitalsUser user, JsonObject changes) =>
        WriteAsync(action, AuditEntityTypes.User, user.Id.ToString(), user.Id, user.DisplayName, changes);

    private async Task WriteAsync(AuditAction action, string entityType, string entityId, Guid? userId, string userName, JsonObject changes)
    {
        try
        {
            var context = http.HttpContext;
            if (context?.Connection.RemoteIpAddress is { } address)
            {
                changes["ip"] = (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).ToString();
            }

            if (context?.Request.Headers.UserAgent.ToString() is { Length: > 0 } agent)
            {
                changes["userAgent"] = agent.Length <= MaxUserAgentLength ? agent : agent[..MaxUserAgentLength];
            }

            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
            db.AuditEvents.Add(new AuditEventEntity
            {
                At = clock.GetUtcNow().UtcDateTime,
                UserId = userId,
                UserName = Shortened(userName, ColumnLengths.UserName),
                EntityType = entityType,
                EntityId = Shortened(entityId, ColumnLengths.AuditEntityId),
                Action = action,
                Changes = changes.ToJsonString(),
            });
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "The audit log couldn’t record a {Action} event for {Who}; the sign-in went on.", action.ToString(), userName);
        }
    }

    private static JsonObject With(string with, JsonObject? more)
    {
        var changes = new JsonObject { ["with"] = with };
        foreach (var (key, value) in more ?? [])
        {
            changes[key] = value?.DeepClone();
        }

        return changes;
    }

    private static string Shortened(string value, int length) => value.Length <= length ? value : value[..length];
}
