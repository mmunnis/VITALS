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
/// for an anonymous one, it is <see cref="SystemUser"/>: the application acting on its own behalf.
/// </summary>
public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Guid? UserId => Principal is { } user && Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public string DisplayName => Principal switch
    {
        null => SystemUser.Instance.DisplayName,
        var user when user.FindFirstValue(VitalsClaims.DisplayName) is { Length: > 0 } name => name,
        var user => user.Identity?.Name ?? SystemUser.Instance.DisplayName,
    };

    private ClaimsPrincipal? Principal => accessor.HttpContext?.User is { Identity.IsAuthenticated: true } user ? user : null;
}
