using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vitals.Data.Entities;

namespace Vitals.Data.Configurations;

internal sealed class LookupValueConfiguration : IEntityTypeConfiguration<LookupValueEntity>
{
    public void Configure(EntityTypeBuilder<LookupValueEntity> builder)
    {
        builder.ToTable("LookupValues");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.Category).HasMaxLength(ColumnLengths.LookupCategory);
        builder.Property(l => l.Code).HasMaxLength(ColumnLengths.Code);
        builder.Property(l => l.Label).HasMaxLength(ColumnLengths.Label);
        builder.Property(l => l.InverseLabel).HasMaxLength(ColumnLengths.Label);

        // A safety net only: LookupService also rejects codes that differ just by case.
        builder.HasIndex(l => new { l.Category, l.Code }).IsUnique();
    }
}

internal sealed class AppSettingConfiguration : IEntityTypeConfiguration<AppSettingEntity>
{
    public void Configure(EntityTypeBuilder<AppSettingEntity> builder)
    {
        builder.ToTable("AppSettings");
        builder.HasKey(s => s.Key);
        builder.Property(s => s.Key).HasMaxLength(ColumnLengths.SettingKey);
    }
}

internal sealed class CounterConfiguration : IEntityTypeConfiguration<CounterEntity>
{
    public void Configure(EntityTypeBuilder<CounterEntity> builder)
    {
        builder.ToTable("Counters");
        builder.HasKey(c => c.Name);
        builder.Property(c => c.Name).HasMaxLength(ColumnLengths.CounterName);
        builder.Property(c => c.Value).IsConcurrencyToken();
    }
}
