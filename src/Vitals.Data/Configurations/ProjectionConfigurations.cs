using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vitals.Data.Entities;

namespace Vitals.Data.Configurations;

internal sealed class ExpiryWatchConfiguration : IEntityTypeConfiguration<ExpiryWatchEntity>
{
    public void Configure(EntityTypeBuilder<ExpiryWatchEntity> builder)
    {
        builder.ToTable("ExpiryWatches");
        builder.HasKey(w => w.Id);
        builder.Property(w => w.Id).ValueGeneratedNever();
        builder.Property(w => w.FieldKey).HasMaxLength(ColumnLengths.FieldKey);
        builder.Property(w => w.Name).HasMaxLength(ColumnLengths.ExpiryWatchName);

        // No unique key on (RecordId, FieldKey, ItemId): duplicates are legitimate (spec 11, Projections).
        builder.HasIndex(w => w.RecordId);
        builder.HasIndex(w => w.SystemId);
        builder.HasIndex(w => w.ExpiresOn);
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(w => w.RecordId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(w => w.SystemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class FieldIndexConfiguration : IEntityTypeConfiguration<FieldIndexEntity>
{
    public void Configure(EntityTypeBuilder<FieldIndexEntity> builder)
    {
        builder.ToTable("FieldIndex");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).ValueGeneratedNever();
        builder.Property(f => f.FieldKey).HasMaxLength(ColumnLengths.FieldKey);
        builder.Property(f => f.Value).HasMaxLength(ColumnLengths.IndexValue);
        builder.HasIndex(f => new { f.TermKind, f.Value });
        builder.HasIndex(f => f.RecordId);
        builder.HasIndex(f => f.SystemId);
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(f => f.RecordId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(f => f.SystemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class RecordContactConfiguration : IEntityTypeConfiguration<RecordContactEntity>
{
    public void Configure(EntityTypeBuilder<RecordContactEntity> builder)
    {
        builder.ToTable("RecordContacts");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Name).HasMaxLength(ColumnLengths.Name);
        builder.Property(c => c.Email).HasMaxLength(ColumnLengths.Email);

        // "Only mine" finds a person's records by their email.
        builder.HasIndex(c => c.Email);
        builder.HasIndex(c => c.RecordId);
        builder.HasIndex(c => c.SystemId);
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(c => c.RecordId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(c => c.SystemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MissingFieldConfiguration : IEntityTypeConfiguration<MissingFieldEntity>
{
    public void Configure(EntityTypeBuilder<MissingFieldEntity> builder)
    {
        builder.ToTable("MissingFields");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.FieldKey).HasMaxLength(ColumnLengths.FieldKey);
        builder.Property(m => m.Label).HasMaxLength(ColumnLengths.Label);
        builder.HasIndex(m => m.RecordId);
        builder.HasIndex(m => m.SystemId);
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(m => m.RecordId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(m => m.SystemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
