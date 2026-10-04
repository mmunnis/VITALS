using Microsoft.EntityFrameworkCore;
using Vitals.Data.Conversions;
using Vitals.Data.Entities;

namespace Vitals.Data;

/// <summary>
/// The VITALS database. Portable between SQLite and SQL Server: no provider-specific SQL, JSON stored as text,
/// UTC DateTime timestamps, DateOnly calendar dates and enums stored as strings.
/// </summary>
public sealed class VitalsDbContext(DbContextOptions<VitalsDbContext> options) : DbContext(options)
{
    public DbSet<RecordEntity> Records => Set<RecordEntity>();

    public DbSet<TemplateEntity> Templates => Set<TemplateEntity>();

    public DbSet<TemplateVersionEntity> TemplateVersions => Set<TemplateVersionEntity>();

    public DbSet<KnowledgeEntryEntity> KnowledgeEntries => Set<KnowledgeEntryEntity>();

    public DbSet<ReviewEntity> Reviews => Set<ReviewEntity>();

    public DbSet<RecordLinkEntity> RecordLinks => Set<RecordLinkEntity>();

    public DbSet<AttachmentEntity> Attachments => Set<AttachmentEntity>();

    public DbSet<LookupValueEntity> LookupValues => Set<LookupValueEntity>();

    public DbSet<AppSettingEntity> AppSettings => Set<AppSettingEntity>();

    public DbSet<CounterEntity> Counters => Set<CounterEntity>();

    public DbSet<ExpiryWatchEntity> ExpiryWatches => Set<ExpiryWatchEntity>();

    public DbSet<FieldIndexEntity> FieldIndex => Set<FieldIndexEntity>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(ColumnLengths.Enum);
        configurationBuilder.Properties<List<string>>().HaveConversion<StringListJsonConverter, StringListComparer>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(VitalsDbContext).Assembly);
}
