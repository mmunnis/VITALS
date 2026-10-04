using Microsoft.EntityFrameworkCore;
using Vitals.Data.Entities;
using Vitals.Data.Tests.Support;

namespace Vitals.Data.Tests.Users;

public sealed class IdentityModelTests : IDisposable
{
    private readonly TestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public void User_ids_are_version_7_guids_assigned_in_code()
    {
        var user = new VitalsUser("mmunnis");

        Assert.Equal(7, user.Id.Version);
        Assert.Equal("mmunnis", user.UserName);
        Assert.True(user.IsActive);
        Assert.False(string.IsNullOrEmpty(user.SecurityStamp));
    }

    [Fact]
    public async Task Users_are_stored_with_their_display_name_and_active_flag()
    {
        await using (var db = _database.CreateContext())
        {
            db.Users.Add(User("mmunnis", "Michael Munnis", isActive: false));
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        var stored = await read.Users.SingleAsync();
        Assert.Equal("Michael Munnis", stored.DisplayName);
        Assert.False(stored.IsActive);
    }

    [Fact]
    public async Task Lockout_end_is_stored_as_a_utc_timestamp_and_read_back_with_offset_zero()
    {
        await using (var db = _database.CreateContext())
        {
            var user = User("mmunnis", "Michael Munnis");
            user.LockoutEnd = new DateTimeOffset(2026, 10, 4, 10, 45, 0, TimeSpan.FromHours(-4));
            db.Users.Add(user);
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        var raw = await read.Database.SqlQueryRaw<string>("""SELECT "LockoutEnd" AS "Value" FROM "AspNetUsers" """).SingleAsync();
        Assert.StartsWith("2026-10-04 14:45:00", raw);
        var stored = (await read.Users.SingleAsync()).LockoutEnd!.Value;
        Assert.Equal(new DateTimeOffset(2026, 10, 4, 14, 45, 0, TimeSpan.Zero), stored);
        Assert.Equal(TimeSpan.Zero, stored.Offset);
    }

    [Fact]
    public async Task Lockout_end_can_be_compared_in_a_query()
    {
        await using (var db = _database.CreateContext())
        {
            var locked = User("locked", "Locked User");
            locked.LockoutEnd = new DateTimeOffset(2026, 10, 4, 15, 0, 0, TimeSpan.Zero);
            var expired = User("expired", "Expired Lockout");
            expired.LockoutEnd = new DateTimeOffset(2026, 10, 4, 13, 0, 0, TimeSpan.Zero);
            db.Users.AddRange(locked, expired);
            await db.SaveChangesAsync();
        }

        await using var read = _database.CreateContext();
        var now = new DateTimeOffset(2026, 10, 4, 14, 30, 0, TimeSpan.Zero);
        var lockedOut = await read.Users.Where(u => u.LockoutEnd > now).Select(u => u.UserName).ToListAsync();

        Assert.Equal(["locked"], lockedOut);
    }

    [Fact]
    public async Task Preferences_need_an_existing_user()
    {
        await using var db = _database.CreateContext();
        db.UserPreferences.Add(new UserPreferencesEntity { UserId = Guid.CreateVersion7(), Json = "{}" });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    internal static VitalsUser User(string userName, string displayName, bool isActive = true) => new(userName)
    {
        NormalizedUserName = userName.ToUpperInvariant(),
        DisplayName = displayName,
        IsActive = isActive,
    };
}
