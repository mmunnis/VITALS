using System.Security.Claims;
using Vitals.Data;

namespace Vitals.Api.Auth;

/// <summary>Claim types VITALS adds to the sign-in cookie.</summary>
public static class VitalsClaims
{
    public const string DisplayName = "vitals:display_name";
}

/// <summary>
/// The signed-in user of the current request, for the domain services (CreatedBy, UpdatedBy). Outside a request, or
/// for an anonymous one, it is <see cref="SystemUser"/>: the application acting on its own behalf, unless background
/// work for a person runs as them (<see cref="ActAs"/>).
/// </summary>
public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private static readonly AsyncLocal<Acting?> Background = new();

    public Guid? UserId => Background.Value is { } acting ? acting.UserId
        : Principal is { } user && Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public string DisplayName => Background.Value?.DisplayName ?? Principal switch
    {
        null => SystemUser.Instance.DisplayName,
        var user when user.FindFirstValue(VitalsClaims.DisplayName) is { Length: > 0 } name => name,
        var user => user.Identity?.Name ?? SystemUser.Instance.DisplayName,
    };

    private ClaimsPrincipal? Principal => accessor.HttpContext?.User is { Identity.IsAuthenticated: true } user ? user : null;

    /// <summary>
    /// Runs the rest of this flow of work (and what it awaits) as the person who asked for it, until the returned value
    /// is disposed: a bulk export, made in the background, says who exported it as the person who started it.
    /// </summary>
    internal static IDisposable ActAs(Guid? userId, string displayName)
    {
        var previous = Background.Value;
        Background.Value = new Acting(userId, displayName);
        return new Restore(previous);
    }

    private sealed record Acting(Guid? UserId, string DisplayName);

    private sealed class Restore(Acting? previous) : IDisposable
    {
        public void Dispose() => Background.Value = previous;
    }
}
