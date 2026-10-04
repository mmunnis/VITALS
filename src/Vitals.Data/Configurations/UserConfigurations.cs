using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vitals.Data.Entities;

namespace Vitals.Data.Configurations;

internal sealed class VitalsUserConfiguration : IEntityTypeConfiguration<VitalsUser>
{
    public void Configure(EntityTypeBuilder<VitalsUser> builder)
    {
        builder.Property(u => u.DisplayName).HasMaxLength(ColumnLengths.UserName);
    }
}

/// <summary>
/// Identity sizes these keys from IdentityOptions.Stores.MaxLengthForKeys, which only the app's service provider
/// supplies. Sizing them here as well keeps the design-time model (dotnet ef, the migration tests) identical to the
/// app's, and keeps the composite keys under SQL Server's 900-byte limit for clustered keys.
/// </summary>
internal sealed class IdentityUserLoginConfiguration : IEntityTypeConfiguration<IdentityUserLogin<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserLogin<Guid>> builder)
    {
        builder.Property(l => l.LoginProvider).HasMaxLength(ColumnLengths.IdentityKey);
        builder.Property(l => l.ProviderKey).HasMaxLength(ColumnLengths.IdentityKey);
    }
}

internal sealed class IdentityUserTokenConfiguration : IEntityTypeConfiguration<IdentityUserToken<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserToken<Guid>> builder)
    {
        builder.Property(t => t.LoginProvider).HasMaxLength(ColumnLengths.IdentityKey);
        builder.Property(t => t.Name).HasMaxLength(ColumnLengths.IdentityKey);
    }
}

internal sealed class UserPreferencesConfiguration : IEntityTypeConfiguration<UserPreferencesEntity>
{
    public void Configure(EntityTypeBuilder<UserPreferencesEntity> builder)
    {
        builder.ToTable("UserPreferences");
        builder.HasKey(p => p.UserId);
        builder.Property(p => p.UserId).ValueGeneratedNever();
        builder.HasOne<VitalsUser>()
            .WithOne()
            .HasForeignKey<UserPreferencesEntity>(p => p.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
