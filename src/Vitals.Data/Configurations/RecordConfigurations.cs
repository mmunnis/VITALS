using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vitals.Data.Entities;

namespace Vitals.Data.Configurations;

internal sealed class RecordConfiguration : IEntityTypeConfiguration<RecordEntity>
{
    public void Configure(EntityTypeBuilder<RecordEntity> builder)
    {
        builder.ToTable("Records");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.HasDiscriminator<string>("Kind")
            .HasValue<SystemRecord>("System")
            .HasValue<ComponentRecord>("Component");
        builder.Property<string>("Kind").HasMaxLength(ColumnLengths.Discriminator);

        builder.Property(r => r.Name).HasMaxLength(ColumnLengths.Name);
        builder.Property(r => r.ShortDescription).HasMaxLength(ColumnLengths.ShortDescription);
        builder.Property(r => r.TypeCode).HasMaxLength(ColumnLengths.Code);
        builder.Property(r => r.OwnerName).HasMaxLength(ColumnLengths.Name);
        builder.Property(r => r.OwnerEmail).HasMaxLength(ColumnLengths.Email);
        builder.Property(r => r.LastReviewedBy).HasMaxLength(ColumnLengths.UserName);
        builder.Property(r => r.CreatedBy).HasMaxLength(ColumnLengths.UserName);
        builder.Property(r => r.UpdatedBy).HasMaxLength(ColumnLengths.UserName);
        builder.Property(r => r.ConcurrencyStamp).IsConcurrencyToken();

        builder.HasOne<TemplateVersionEntity>()
            .WithMany()
            .HasForeignKey(r => new { r.TemplateId, r.TemplateVersion })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(r => r.NextReviewDue);
    }
}

internal sealed class SystemRecordConfiguration : IEntityTypeConfiguration<SystemRecord>
{
    public void Configure(EntityTypeBuilder<SystemRecord> builder)
    {
        builder.Property(s => s.ClassCode).HasMaxLength(ColumnLengths.Code);
    }
}

internal sealed class ComponentRecordConfiguration : IEntityTypeConfiguration<ComponentRecord>
{
    public void Configure(EntityTypeBuilder<ComponentRecord> builder)
    {
        builder.HasOne<SystemRecord>()
            .WithMany()
            .HasForeignKey(c => c.SystemId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ComponentRecord>()
            .WithMany()
            .HasForeignKey(c => c.ParentComponentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
