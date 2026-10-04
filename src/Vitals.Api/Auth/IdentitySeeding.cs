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

    /// <summary>
    /// Creates any of the three roles that is missing. <paramref name="afterRoleChecked"/> is for tests: it runs with the
    /// role's name after the check says the role is missing and before it is created, where another instance can get in.
    /// </summary>
    public static async Task EnsureRolesAsync(IServiceProvider services, Func<string, Task>? afterRoleChecked = null)
    {
        var roles = services.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var name in Roles.All)
        {
            if (!await roles.RoleExistsAsync(name))
            {
                if (afterRoleChecked is not null)
                {
                    await afterRoleChecked(name);
                }

                try
                {
                    ThrowIfFailed(await roles.CreateAsync(new IdentityRole<Guid>(name) { Id = Guid.CreateVersion7() }), $"The {name} role could not be created.");
                }
                catch (Exception ex) when (ex is InvalidOperationException or DbUpdateException)
                {
                    // Another instance starting at the same moment may have created the role first: that is success.
                    // Anything else is rethrown.
                    services.GetRequiredService<VitalsDbContext>().ChangeTracker.Clear();
                    if (!await roles.RoleExistsAsync(name))
                    {
                        throw;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Creates <c>admin</c> as an Administrator when no users exist and Seed:AdminPassword is set. A password that
    /// Identity rejects stops startup with Identity's messages. Without the setting nothing is created, and a warning
    /// says so. Returns true when the account was created. <paramref name="afterChecks"/> is for tests: it runs after the
    /// checks say the account is needed and before it is created, where another instance can get in.
    /// </summary>
    public static async Task<bool> SeedAdminAsync(IServiceProvider services, IConfiguration configuration, Func<Task>? afterChecks = null)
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

        if (afterChecks is not null)
        {
            await afterChecks();
        }

        var db = services.GetRequiredService<VitalsDbContext>();
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            var admin = new VitalsUser(AdminUserName) { DisplayName = AdminDisplayName };
            ThrowIfFailed(await users.CreateAsync(admin, password), $"{AdminPasswordKey} was rejected.");
            ThrowIfFailed(await users.AddToRoleAsync(admin, Roles.Administrator), "The administrator account could not be given the Administrator role.");
            await transaction.CommitAsync();
        }
        catch (Exception ex) when (ex is InvalidOperationException or DbUpdateException)
        {
            // Another instance starting at the same moment may have seeded the empty database first: its account stands,
            // and this one has nothing to do. Anything else is rethrown.
            db.ChangeTracker.Clear();
            if (!await users.Users.AnyAsync())
            {
                throw;
            }

            logger.LogInformation("Another instance created the first account while this one was starting; nothing to do.");
            return false;
        }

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
