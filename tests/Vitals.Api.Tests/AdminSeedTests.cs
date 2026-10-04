using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Auth;
using Vitals.Api.Tests.Support;
using Vitals.Data.Entities;

namespace Vitals.Api.Tests;

public class AdminSeedTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public async Task The_admin_account_is_created_when_no_users_exist()
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<VitalsUser>>();

        var admin = await users.FindByNameAsync("admin");

        Assert.NotNull(admin);
        Assert.Equal("Administrator", admin.DisplayName);
        Assert.True(admin.IsActive);
        Assert.Equal([Roles.Administrator], await users.GetRolesAsync(admin));
        Assert.True(await users.CheckPasswordAsync(admin, VitalsApiFactory.AdminPassword));
    }

    [Fact]
    public async Task The_three_roles_exist()
    {
        using var scope = factory.Services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();

        Assert.Equal([Roles.Administrator, Roles.Editor, Roles.Reader], await roles.Roles.Select(r => r.Name!).OrderBy(n => n).ToListAsync());
    }

    [Fact]
    public async Task Seeding_again_changes_nothing()
    {
        using var scope = factory.Services.CreateScope();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Seed:AdminPassword"] = "Another-Pass9" }).Build();

        await IdentitySeeding.EnsureRolesAsync(scope.ServiceProvider);
        var created = await IdentitySeeding.SeedAdminAsync(scope.ServiceProvider, configuration);

        var users = scope.ServiceProvider.GetRequiredService<UserManager<VitalsUser>>();
        Assert.False(created);
        Assert.True(await users.CheckPasswordAsync((await users.FindByNameAsync("admin"))!, VitalsApiFactory.AdminPassword));
        Assert.Equal(3, await scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>().Roles.CountAsync());
    }

    [Fact]
    public async Task Without_a_password_no_account_is_created()
    {
        using var scope = factory.With(("Seed:AdminPassword", "")).Services.CreateScope();

        Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<UserManager<VitalsUser>>().Users.CountAsync());
    }

    [Fact]
    public void A_rejected_password_stops_startup_with_identitys_messages()
    {
        var error = Assert.Throws<InvalidOperationException>(() => factory.With(("Seed:AdminPassword", "short")).CreateClient());

        Assert.StartsWith("Seed:AdminPassword was rejected. Passwords must be at least 6 characters.", error.Message, StringComparison.Ordinal);
    }
}
