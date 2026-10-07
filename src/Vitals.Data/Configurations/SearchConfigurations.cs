using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vitals.Data.Entities;

namespace Vitals.Data.Configurations;

internal sealed class AttachmentTextConfiguration : IEntityTypeConfiguration<AttachmentTextEntity>
{
    public void Configure(EntityTypeBuilder<AttachmentTextEntity> builder)
    {
        builder.ToTable("AttachmentText");
        builder.HasKey(t => new { t.AttachmentId, t.Page });
        builder.Property(t => t.Name).HasMaxLength(ColumnLengths.Label);
        builder.Property(t => t.Reason).HasMaxLength(ColumnLengths.ShortDescription);
        builder.HasOne<AttachmentEntity>()
            .WithMany()
            .HasForeignKey(t => t.AttachmentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class SearchChangeConfiguration : IEntityTypeConfiguration<SearchChangeEntity>
{
    public void Configure(EntityTypeBuilder<SearchChangeEntity> builder)
    {
        builder.ToTable("SearchChanges");
        builder.HasKey(c => c.Sequence);

        // Given by the database: IDENTITY on SQL Server, AUTOINCREMENT on SQLite (never reused, even after trimming).
        builder.Property(c => c.Sequence).ValueGeneratedOnAdd();
        builder.HasIndex(c => c.At);
    }
}
