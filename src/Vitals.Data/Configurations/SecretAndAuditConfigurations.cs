using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vitals.Data.Entities;

namespace Vitals.Data.Configurations;

internal sealed class SecretValueConfiguration : IEntityTypeConfiguration<SecretValueEntity>
{
    public const int NonceBytes = 12;
    public const int TagBytes = 16;

    public void Configure(EntityTypeBuilder<SecretValueEntity> builder)
    {
        builder.ToTable("SecretValues");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.FieldKey).HasMaxLength(ColumnLengths.FieldKey);
        builder.Property(s => s.Nonce).HasMaxLength(NonceBytes);
        builder.Property(s => s.Tag).HasMaxLength(TagBytes);
        builder.Property(s => s.KeyId).HasMaxLength(ColumnLengths.SecretKeyId);
        builder.Property(s => s.UpdatedBy).HasMaxLength(ColumnLengths.UserName);

        // One stored value per secret. Item ids are unique within a field, not across fields.
        builder.HasIndex(s => new { s.RecordId, s.FieldKey, s.ItemId }).IsUnique();
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(s => s.RecordId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AuditEventConfiguration : IEntityTypeConfiguration<AuditEventEntity>
{
    public void Configure(EntityTypeBuilder<AuditEventEntity> builder)
    {
        builder.ToTable("AuditEvents");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.UserName).HasMaxLength(ColumnLengths.UserName);
        builder.Property(a => a.EntityType).HasMaxLength(ColumnLengths.AuditEntityType);
        builder.Property(a => a.EntityId).HasMaxLength(ColumnLengths.AuditEntityId);

        // No foreign keys: an event must outlive the row it describes (a deleted knowledge entry, a deleted link).
        builder.HasIndex(a => a.At);
        builder.HasIndex(a => new { a.RecordId, a.At });
        builder.HasIndex(a => new { a.EntityType, a.EntityId });
        builder.HasIndex(a => new { a.EntityId, a.At });

        // A person's latest changes, record by record (the dashboard's "Recently updated by you", which leaves exports
        // and reveals out): the whole query is answered from this index.
        builder.HasIndex(a => new { a.UserId, a.RecordId, a.At, a.Action });

        // The Audit log (sub-project 7), newest first: by action (sign-in activity, its daily clean-up, the overview's
        // counts), by person, and by kind of thing (the Area filter).
        builder.HasIndex(a => new { a.Action, a.At });
        builder.HasIndex(a => new { a.UserId, a.At });
        builder.HasIndex(a => new { a.EntityType, a.At });
    }
}
