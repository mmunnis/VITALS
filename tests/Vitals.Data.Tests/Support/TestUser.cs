namespace Vitals.Data.Tests.Support;

internal sealed class TestUser(string displayName = "Michael Munnis") : ICurrentUser
{
    public Guid? UserId { get; } = Guid.CreateVersion7();

    public string DisplayName { get; } = displayName;
}
