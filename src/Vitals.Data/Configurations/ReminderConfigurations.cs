using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vitals.Data.Entities;

namespace Vitals.Data.Configurations;

internal sealed class ReminderItemConfiguration : IEntityTypeConfiguration<ReminderItemEntity>
{
    public void Configure(EntityTypeBuilder<ReminderItemEntity> builder)
    {
        builder.ToTable("ReminderItems");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.FieldKey).HasMaxLength(ColumnLengths.FieldKey);
        builder.Property(r => r.Name).HasMaxLength(ColumnLengths.ExpiryWatchName);
        builder.Property(r => r.OpenKey).HasMaxLength(ColumnLengths.SettingKey);
        builder.Property(r => r.ClosedBy).HasMaxLength(ColumnLengths.UserName);

        // One open item for each thing, whichever server (or person) opens it; closed items keep no key.
        builder.HasIndex(r => r.OpenKey).IsUnique();
        builder.HasIndex(r => r.RecordId);
        builder.HasIndex(r => r.SystemId);
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(r => r.RecordId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<RecordEntity>()
            .WithMany()
            .HasForeignKey(r => r.SystemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ReminderAcknowledgementConfiguration : IEntityTypeConfiguration<ReminderAcknowledgementEntity>
{
    public void Configure(EntityTypeBuilder<ReminderAcknowledgementEntity> builder)
    {
        builder.ToTable("ReminderAcknowledgements");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.UserName).HasMaxLength(ColumnLengths.UserName);
        builder.Property(a => a.Note).HasMaxLength(ColumnLengths.Note);
        builder.HasIndex(a => new { a.ReminderId, a.At });
        builder.HasIndex(a => a.RecordId);
        builder.HasIndex(a => a.At);
        builder.HasOne<ReminderItemEntity>()
            .WithMany()
            .HasForeignKey(a => a.ReminderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ReminderDeliveryConfiguration : IEntityTypeConfiguration<ReminderDeliveryEntity>
{
    public void Configure(EntityTypeBuilder<ReminderDeliveryEntity> builder)
    {
        builder.ToTable("ReminderDeliveries");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.Property(d => d.Email).HasMaxLength(ColumnLengths.Email);
        builder.Property(d => d.Name).HasMaxLength(ColumnLengths.Name);
        builder.Property(d => d.Problem).HasMaxLength(ColumnLengths.Description);
        builder.Property(d => d.Subject).HasMaxLength(ColumnLengths.ShortDescription);
        builder.HasIndex(d => d.RunId);
        builder.HasIndex(d => new { d.State, d.CreatedAt });
        builder.HasIndex(d => d.CreatedAt);
        builder.HasIndex(d => d.Email);
        builder.HasOne<ReminderRunEntity>()
            .WithMany()
            .HasForeignKey(d => d.RunId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ReminderDeliveryItemConfiguration : IEntityTypeConfiguration<ReminderDeliveryItemEntity>
{
    public void Configure(EntityTypeBuilder<ReminderDeliveryItemEntity> builder)
    {
        builder.ToTable("ReminderDeliveryItems");
        builder.HasKey(i => new { i.DeliveryId, i.ReminderId });
        builder.HasIndex(i => i.ReminderId);
        builder.HasOne<ReminderDeliveryEntity>()
            .WithMany()
            .HasForeignKey(i => i.DeliveryId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ReminderItemEntity>()
            .WithMany()
            .HasForeignKey(i => i.ReminderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ReminderRunConfiguration : IEntityTypeConfiguration<ReminderRunEntity>
{
    public void Configure(EntityTypeBuilder<ReminderRunEntity> builder)
    {
        builder.ToTable("ReminderRuns");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Owner).HasMaxLength(ColumnLengths.Name);
        builder.Property(r => r.Server).HasMaxLength(ColumnLengths.Name);
        builder.Property(r => r.Problem).HasMaxLength(ColumnLengths.Description);

        // One run a day, whichever server takes it.
        builder.HasIndex(r => r.Day).IsUnique();
    }
}
