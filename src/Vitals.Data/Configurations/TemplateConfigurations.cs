using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vitals.Data.Entities;

namespace Vitals.Data.Configurations;

internal sealed class TemplateConfiguration : IEntityTypeConfiguration<TemplateEntity>
{
    public void Configure(EntityTypeBuilder<TemplateEntity> builder)
    {
        builder.ToTable("Templates");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Name).HasMaxLength(ColumnLengths.Name);
        builder.Property(t => t.Description).HasMaxLength(ColumnLengths.Description);
        builder.Property(t => t.CurrentVersion).IsConcurrencyToken();
        builder.Property(t => t.CreatedBy).HasMaxLength(ColumnLengths.UserName);
        builder.Property(t => t.UpdatedBy).HasMaxLength(ColumnLengths.UserName);
    }
}

internal sealed class TemplateVersionConfiguration : IEntityTypeConfiguration<TemplateVersionEntity>
{
    public void Configure(EntityTypeBuilder<TemplateVersionEntity> builder)
    {
        builder.ToTable("TemplateVersions");
        builder.HasKey(v => new { v.TemplateId, v.Version });
        builder.Property(v => v.Version).ValueGeneratedNever();
        builder.Property(v => v.CreatedBy).HasMaxLength(ColumnLengths.UserName);
        builder.HasOne<TemplateEntity>()
            .WithMany()
            .HasForeignKey(v => v.TemplateId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
