using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Attachments;
using Vitals.Data.Audit;
using Vitals.Data.Dashboard;
using Vitals.Data.Export;
using Vitals.Data.Knowledge;
using Vitals.Data.Links;
using Vitals.Data.Lookups;
using Vitals.Data.Records;
using Vitals.Data.Reminders;
using Vitals.Data.Reviews;
using Vitals.Data.Search;
using Vitals.Data.Secrets;
using Vitals.Data.Seeding;
using Vitals.Data.Settings;
using Vitals.Data.Templates;
using Vitals.Data.Users;
using Vitals.Email;

namespace Vitals.Data;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the DbContext (provider from Database:Provider, connection string ConnectionStrings:Vitals),
    /// the Core services, the domain services, <see cref="TimeProvider.System"/> and <see cref="SystemUser"/> as the acting user.
    /// Every context gets the <see cref="AuditInterceptor"/>, so every audited change writes its audit event, and the
    /// <see cref="SearchChangeInterceptor"/>, so every change search shows writes a change feed row. The secret
    /// keys are read from configuration (Secrets:ActiveKeyId, Secrets:Keys) when they are first needed; the API resolves
    /// <see cref="SecretKeyRing"/> at startup, so a missing or malformed key stops it there. Attachments are stored in the
    /// database (<see cref="DatabaseAttachmentStore"/>), within the limits <see cref="StorageOptions"/> sets; the API binds
    /// those options from the Storage section and checks them at startup.
    /// The host registers the <see cref="Core.Search.IAttachmentTextExtractor"/> that reads uploads' text for search.
    /// Configuration is read when the first DbContext is created, so values added after this call still apply.
    /// Register your own FieldTypeRegistry, TimeProvider or ICurrentUser before calling this to replace the defaults.
    /// Domain services are scoped, so the services of one request share one DbContext. Logging is added if the host has
    /// not added it (the review recompute logs what it could not update).
    /// </summary>
    public static IServiceCollection AddVitalsData(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<VitalsDbContext>((provider, options) => VitalsDbOptions.Configure(
                options,
                VitalsDbOptions.ReadProvider(configuration),
                VitalsDbOptions.ReadConnectionString(configuration))
            .AddInterceptors(provider.GetRequiredService<AuditInterceptor>(), provider.GetRequiredService<SearchChangeInterceptor>()));

        services.TryAddSingleton(_ => FieldTypeRegistry.CreateDefault());
        services.TryAddSingleton<TemplateDefinitionValidator>();
        services.TryAddSingleton<DocumentProcessor>();
        services.TryAddSingleton<RecordProjector>();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<ICurrentUser>(SystemUser.Instance);
        services.TryAddSingleton<AuditInterceptor>();
        services.TryAddSingleton<SearchChangeInterceptor>();
        services.TryAddSingleton(_ => SecretKeyRing.FromConfiguration(configuration));
        services.TryAddSingleton<SecretProtector>();
        services.AddLogging();

        services.TryAddScoped<ReviewScheduleService>();
        services.TryAddScoped<LookupService>();
        services.TryAddScoped(provider => ActivatorUtilities.CreateInstance<SettingsService>(provider, configuration));
        services.TryAddScoped<ExportThemeService>();
        services.TryAddScoped<TemplateService>();
        services.TryAddScoped<TemplateReviewService>();
        services.TryAddScoped<RecordService>();
        services.TryAddScoped<KnowledgeEntryService>();
        services.TryAddScoped<ReviewService>();
        services.TryAddScoped<LinkService>();
        services.TryAddScoped<UserPreferencesService>();
        services.TryAddScoped<SecretValueService>();
        services.TryAddScoped<AuditService>();
        services.TryAddScoped<AuditCleanup>();
        services.TryAddSingleton<DiskAttachmentStore>();
        services.TryAddScoped<DatabaseAttachmentStore>();
        services.TryAddScoped<IAttachmentStore>(provider => provider.GetRequiredService<DatabaseAttachmentStore>());
        services.TryAddScoped<AttachmentMove>();
        services.TryAddScoped<AttachmentService>();
        services.TryAddScoped<AttachmentTextPass>();
        services.TryAddScoped<SearchDocumentSource>();
        services.TryAddScoped<SearchFeed>();
        services.TryAddScoped<ExportBuilder>();
        services.TryAddScoped<OnCallBuilder>();
        services.TryAddScoped<DashboardService>();
        services.TryAddScoped<DashboardRowsPass>();
        services.TryAddScoped(provider => ActivatorUtilities.CreateInstance<ReminderSettingsService>(provider, configuration));
        services.TryAddScoped(provider => ActivatorUtilities.CreateInstance<SignInSettingsService>(provider, configuration));
        services.TryAddSingleton<IEmailSender>(_ => new MailKitEmailSender());
        services.TryAddScoped<ReminderRunner>();
        services.TryAddScoped<ReminderService>();
        services.TryAddScoped<ReminderLog>();
        services.TryAddScoped<ReferenceDataSeeder>();
        services.TryAddScoped<SampleDataSeeder>();
        return services;
    }
}
