using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Vitals.Data;
using Vitals.Data.Entities;

namespace Vitals.Api.Auth;

/// <summary>The roles, and the first administrator account (spec 7). Both run at every startup and do nothing when done.</summary>
public static class IdentitySeeding
{
    public const string AdminPasswordKey = "Seed:AdminPassword";
    public const string AdminUserName = "admin";
    public const string AdminDisplayName = "Administrator";
    public const string LoggerName = "Vitals.Api.Seeding";

    /// <summary>Creates any of the three roles that is missing.</summary>
    public static async Task EnsureRolesAsync(IServiceProvider services)
    {
        var roles = services.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var name in Roles.All)
        {
            if (!await roles.RoleExistsAsync(name))
            {
                ThrowIfFailed(await roles.CreateAsync(new IdentityRole<Guid>(name) { Id = Guid.CreateVersion7() }), $"The {name} role could not be created.");
            }
        }
    }

    /// <summary>
    /// Creates <c>admin</c> as an Administrator when no users exist and Seed:AdminPassword is set. A password that
    /// Identity rejects stops startup with Identity's messages. Without the setting nothing is created, and a warning
    /// says so. Returns true when the account was created.
    /// </summary>
    public static async Task<bool> SeedAdminAsync(IServiceProvider services, IConfiguration configuration)
    {
        var users = services.GetRequiredService<UserManager<VitalsUser>>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(LoggerName);
        if (await users.Users.AnyAsync())
        {
            return false;
        }

        var password = configuration[AdminPasswordKey];
        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("No users exist and {Setting} is not set, so no administrator account was created.", AdminPasswordKey);
            return false;
        }

        var db = services.GetRequiredService<VitalsDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var admin = new VitalsUser(AdminUserName) { DisplayName = AdminDisplayName };
        ThrowIfFailed(await users.CreateAsync(admin, password), $"{AdminPasswordKey} was rejected.");
        ThrowIfFailed(await users.AddToRoleAsync(admin, Roles.Administrator), "The administrator account could not be given the Administrator role.");
        await transaction.CommitAsync();
        logger.LogInformation("Created the administrator account '{UserName}'.", AdminUserName);
        return true;
    }

    private static void ThrowIfFailed(IdentityResult result, string message)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"{message} {string.Join(" ", result.Errors.Select(e => e.Description))}");
        }
    }
}
