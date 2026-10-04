using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vitals.Data.Entities;

namespace Vitals.Data.Configurations;

internal sealed class KnowledgeEntryConfiguration : IEntityTypeConfiguration<KnowledgeEntryEntity>
{
    public void Configure(EntityTypeBuilder<KnowledgeEntryEntity> builder)
    {
        builder.ToTable("KnowledgeEntries");
        builder.HasKey(k => k.Id);
        builder.Property(k => k.Id).ValueGeneratedNever();
        builder.HasIndex(k => k.Number).IsUnique();
        builder.Property(k => k.Title).HasMaxLength(ColumnLengths.Title);
        builder.Property(k => k.CreatedBy).HasMaxLength(ColumnLengths.UserName);
        builder.Property(k => k.UpdatedBy).HasMaxLength(ColumnLengths.UserName);
        builder.Property(k => k.ConcurrencyStamp).IsConcurrencyToken();
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(k => k.RecordId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ReviewConfiguration : IEntityTypeConfiguration<ReviewEntity>
{
    public void Configure(EntityTypeBuilder<ReviewEntity> builder)
    {
        builder.ToTable("Reviews");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.ReviewedBy).HasMaxLength(ColumnLengths.UserName);
        builder.Property(r => r.Note).HasMaxLength(ColumnLengths.Note);
        builder.HasIndex(r => new { r.RecordId, r.ReviewedAt });
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(r => r.RecordId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class RecordLinkConfiguration : IEntityTypeConfiguration<RecordLinkEntity>
{
    public void Configure(EntityTypeBuilder<RecordLinkEntity> builder)
    {
        builder.ToTable("RecordLinks");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.LinkTypeCode).HasMaxLength(ColumnLengths.Code);
        builder.Property(l => l.Note).HasMaxLength(ColumnLengths.Note);

        // One link of a type between two records. LinkService (Phase 2b) checks first and stores the lookup's spelling of
        // the code, so SQLite (case-sensitive) and SQL Server (case-insensitive) agree; this index is the safety net.
        builder.HasIndex(l => new { l.FromRecordId, l.ToRecordId, l.LinkTypeCode }).IsUnique();
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(l => l.FromRecordId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(l => l.ToRecordId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AttachmentConfiguration : IEntityTypeConfiguration<AttachmentEntity>
{
    public void Configure(EntityTypeBuilder<AttachmentEntity> builder)
    {
        builder.ToTable("Attachments");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.FileName).HasMaxLength(ColumnLengths.FileName);
        builder.Property(a => a.ContentType).HasMaxLength(ColumnLengths.ContentType);
        builder.Property(a => a.Sha256).HasMaxLength(ColumnLengths.Sha256);
        builder.Property(a => a.StoragePath).HasMaxLength(ColumnLengths.StoragePath);
        builder.Property(a => a.UploadedBy).HasMaxLength(ColumnLengths.UserName);
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(a => a.RecordId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
