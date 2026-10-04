using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Vitals.Data.Entities;

namespace Vitals.Api.Auth;

/// <summary>
/// Identity's sign-in manager, refusing users who are no longer active on every request. Sign-in checks
/// <see cref="VitalsUser.IsActive"/> only after the password (AuthEndpoints), so failed guesses against a deactivated
/// account count towards its lockout like any other.
/// </summary>
public sealed class VitalsSignInManager(
    UserManager<VitalsUser> userManager,
    IHttpContextAccessor contextAccessor,
    IUserClaimsPrincipalFactory<VitalsUser> claimsFactory,
    IOptions<IdentityOptions> optionsAccessor,
    ILogger<SignInManager<VitalsUser>> logger,
    IAuthenticationSchemeProvider schemes,
    IUserConfirmation<VitalsUser> confirmation)
    : SignInManager<VitalsUser>(userManager, contextAccessor, claimsFactory, optionsAccessor, logger, schemes, confirmation)
{
    /// <summary>The cookie check that runs on every request: the user must still exist, be active and have the same security stamp.</summary>
    public override async Task<VitalsUser?> ValidateSecurityStampAsync(ClaimsPrincipal? principal) =>
        await base.ValidateSecurityStampAsync(principal) is { IsActive: true } user ? user : null;
}

/// <summary>Adds the display name to the signed-in principal, for <see cref="HttpCurrentUser"/>.</summary>
public sealed class VitalsClaimsPrincipalFactory(
    UserManager<VitalsUser> userManager,
    RoleManager<IdentityRole<Guid>> roleManager,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<VitalsUser, IdentityRole<Guid>>(userManager, roleManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(VitalsUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(VitalsClaims.DisplayName, user.DisplayName));
        return identity;
    }
}
