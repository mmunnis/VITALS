using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Vitals.Data.Audit;
using Vitals.Data.Conversions;
using Vitals.Data.Entities;

namespace Vitals.Data;

/// <summary>
/// The VITALS database. Portable between SQLite and SQL Server: no provider-specific SQL, JSON stored as text,
/// UTC DateTime timestamps, DateOnly calendar dates and enums stored as strings. ASP.NET Core Identity's tables
/// (users, roles and their claims, logins and tokens) live here too, and so do the data-protection keys every server
/// shares (<see cref="IDataProtectionKeyContext"/>).
/// </summary>
public sealed class VitalsDbContext(DbContextOptions<VitalsDbContext> options)
    : IdentityDbContext<VitalsUser, IdentityRole<Guid>, Guid>(options), IDataProtectionKeyContext
{
    public DbSet<RecordEntity> Records => Set<RecordEntity>();

    public DbSet<TemplateEntity> Templates => Set<TemplateEntity>();

    public DbSet<TemplateVersionEntity> TemplateVersions => Set<TemplateVersionEntity>();

    public DbSet<TemplateDraftEntity> TemplateDrafts => Set<TemplateDraftEntity>();

    public DbSet<KnowledgeEntryEntity> KnowledgeEntries => Set<KnowledgeEntryEntity>();

    public DbSet<ReviewEntity> Reviews => Set<ReviewEntity>();

    public DbSet<RecordLinkEntity> RecordLinks => Set<RecordLinkEntity>();

    public DbSet<AttachmentEntity> Attachments => Set<AttachmentEntity>();

    public DbSet<LookupValueEntity> LookupValues => Set<LookupValueEntity>();

    public DbSet<AppSettingEntity> AppSettings => Set<AppSettingEntity>();

    public DbSet<CounterEntity> Counters => Set<CounterEntity>();

    public DbSet<ExpiryWatchEntity> ExpiryWatches => Set<ExpiryWatchEntity>();

    public DbSet<FieldIndexEntity> FieldIndex => Set<FieldIndexEntity>();

    public DbSet<RecordContactEntity> RecordContacts => Set<RecordContactEntity>();

    public DbSet<MissingFieldEntity> MissingFields => Set<MissingFieldEntity>();

    public DbSet<UserPreferencesEntity> UserPreferences => Set<UserPreferencesEntity>();

    public DbSet<SecretValueEntity> SecretValues => Set<SecretValueEntity>();

    public DbSet<AuditEventEntity> AuditEvents => Set<AuditEventEntity>();

    public DbSet<AttachmentTextEntity> AttachmentText => Set<AttachmentTextEntity>();

    public DbSet<SearchChangeEntity> SearchChanges => Set<SearchChangeEntity>();

    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    public DbSet<AttachmentChunkEntity> AttachmentChunks => Set<AttachmentChunkEntity>();

    public DbSet<BulkExportJobEntity> BulkExportJobs => Set<BulkExportJobEntity>();

    public DbSet<BulkExportChunkEntity> BulkExportChunks => Set<BulkExportChunkEntity>();

    public DbSet<ReminderItemEntity> ReminderItems => Set<ReminderItemEntity>();

    public DbSet<ReminderAcknowledgementEntity> ReminderAcknowledgements => Set<ReminderAcknowledgementEntity>();

    public DbSet<ReminderDeliveryEntity> ReminderDeliveries => Set<ReminderDeliveryEntity>();

    public DbSet<ReminderDeliveryItemEntity> ReminderDeliveryItems => Set<ReminderDeliveryItemEntity>();

    public DbSet<ReminderRunEntity> ReminderRuns => Set<ReminderRunEntity>();

    /// <summary>Domain actions to record for the next save (see <see cref="AuditInterceptor"/>).</summary>
    public AuditLabels Audit { get; } = new();

    /// <summary>Change feed rows added for the next save that have not been saved yet (see <see cref="Search.SearchChangeInterceptor"/>).</summary>
    internal List<SearchChangeEntity> PendingSearchChanges { get; } = [];

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>();
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(ColumnLengths.Enum);
        configurationBuilder.Properties<List<string>>().HaveConversion<StringListJsonConverter, StringListComparer>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Identity's tables first, so the configurations below can refine them.
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(VitalsDbContext).Assembly);

        // Lookup codes ignore case (LookupService compares them with OrdinalIgnoreCase). SQL Server's default database
        // collation is already case-insensitive, so it keeps the default; SQLite compares text exactly unless told
        // otherwise, so its unique (Category, Code) index needs NOCASE to reject "saas" next to "SaaS".
        if (Database.IsSqlite())
        {
            modelBuilder.Entity<LookupValueEntity>().Property(l => l.Code).UseCollation("NOCASE");
        }
    }
}
