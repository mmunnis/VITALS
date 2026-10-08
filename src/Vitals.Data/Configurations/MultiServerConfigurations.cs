using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vitals.Data.Entities;

namespace Vitals.Data.Configurations;

internal sealed class DataProtectionKeyConfiguration : IEntityTypeConfiguration<DataProtectionKey>
{
    public void Configure(EntityTypeBuilder<DataProtectionKey> builder) => builder.ToTable("DataProtectionKeys");
}

internal sealed class AttachmentChunkConfiguration : IEntityTypeConfiguration<AttachmentChunkEntity>
{
    public void Configure(EntityTypeBuilder<AttachmentChunkEntity> builder)
    {
        builder.ToTable("AttachmentChunks");
        builder.HasKey(c => new { c.FileId, c.ChunkIndex });
    }
}

internal sealed class BulkExportJobConfiguration : IEntityTypeConfiguration<BulkExportJobEntity>
{
    public void Configure(EntityTypeBuilder<BulkExportJobEntity> builder)
    {
        builder.ToTable("BulkExportJobs");
        builder.HasKey(j => j.Id);
        builder.Property(j => j.Id).ValueGeneratedNever();
        builder.Property(j => j.OwnerName).HasMaxLength(ColumnLengths.UserName);
        builder.Property(j => j.LeaseOwner).HasMaxLength(ColumnLengths.Name);
        builder.Property(j => j.Current).HasMaxLength(ColumnLengths.Name);
        builder.Property(j => j.FileName).HasMaxLength(ColumnLengths.FileName);

        // One waiting or running job a person, whichever server took the request (SQL Server leaves the nulls out).
        builder.HasIndex(j => j.ActiveOwnerId).IsUnique();
        builder.HasIndex(j => new { j.State, j.Sequence });
        builder.HasIndex(j => new { j.OwnerId, j.Sequence });
    }
}

internal sealed class BulkExportChunkConfiguration : IEntityTypeConfiguration<BulkExportChunkEntity>
{
    public void Configure(EntityTypeBuilder<BulkExportChunkEntity> builder)
    {
        builder.ToTable("BulkExportChunks");
        builder.HasKey(c => new { c.JobId, c.Attempt, c.ChunkIndex });
    }
}
