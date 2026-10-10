using Microsoft.AspNetCore.Identity;

namespace Vitals.Data.Entities;

/// <summary>
/// A person who signs in to VITALS (spec 6). Local accounts only until single sign-on (sub-project 6), which maps its
/// users to the same roles. The id is a version 7 Guid assigned here, like every other VITALS id.
/// </summary>
public sealed class VitalsUser : IdentityUser<Guid>
{
    public VitalsUser()
    {
        Id = Guid.CreateVersion7();
        SecurityStamp = Guid.NewGuid().ToString();
    }

    public VitalsUser(string userName)
        : this()
    {
        UserName = userName;
    }

    /// <summary>The name shown in the app and written to CreatedBy, UpdatedBy and similar columns.</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>An inactive user cannot sign in, and an open session ends on its next request.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>When the user last signed in (UTC), or null if they never have. Not audited: it changes at every sign-in.</summary>
    public DateTime? LastSignInAt { get; set; }

    /// <summary>How the user last signed in, or null when they never have since VITALS kept it. Not audited.</summary>
    public SignInMethod? LastSignInWith { get; set; }

    /// <summary>When the user last signed in with Microsoft (UTC), or null if they never have. Not audited.</summary>
    public DateTime? LastMicrosoftSignInAt { get; set; }
}

/// <summary>How someone signed in: with a VITALS password, or with Microsoft (the SSO spec, 3.5 choice 5).</summary>
public enum SignInMethod
{
    Password,
    Microsoft,
}

/// <summary>One user's preferences (spec 4.5): a JSON object the client owns. Unknown keys are kept.</summary>
public sealed class UserPreferencesEntity
{
    public Guid UserId { get; set; }

    /// <summary>JSON text.</summary>
    public required string Json { get; set; }
}
