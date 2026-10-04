namespace Vitals.Data;

/// <summary>The person (or the application itself) on whose behalf a service writes. Phase 3 supplies the signed-in user.</summary>
public interface ICurrentUser
{
    /// <summary>The signed-in user's id, or null for work the application does itself (startup, seeding, background jobs).</summary>
    Guid? UserId { get; }

    /// <summary>The name written to CreatedBy, UpdatedBy and similar columns.</summary>
    string DisplayName { get; }
}

/// <summary>The application acting on its own behalf. The default until Phase 3 registers the signed-in user.</summary>
public sealed class SystemUser : ICurrentUser
{
    public static SystemUser Instance { get; } = new();

    private SystemUser()
    {
    }

    public Guid? UserId => null;

    public string DisplayName => "System";
}
