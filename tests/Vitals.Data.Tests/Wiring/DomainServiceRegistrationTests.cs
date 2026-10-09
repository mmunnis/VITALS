using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Core.Search;
using Vitals.Data.Attachments;
using Vitals.Data.Audit;
using Vitals.Data.Dashboard;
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
using Vitals.Search.Extraction;

namespace Vitals.Data.Tests.Wiring;

public class DomainServiceRegistrationTests
{
    private static ServiceProvider BuildProvider(params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Vitals"] = "Data Source=:memory:" })
            .AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value)))
            .Build();
        return new ServiceCollection()
            .AddSingleton<IAttachmentTextExtractor, AttachmentTextExtractor>()
            .AddVitalsData(configuration)
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    [Fact]
    public void Domain_services_resolve_per_scope()
    {
        using var provider = BuildProvider();
        using var first = provider.CreateScope();
        using var second = provider.CreateScope();

        Assert.NotNull(first.ServiceProvider.GetRequiredService<LookupService>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<SettingsService>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<ReviewScheduleService>());
        Assert.Same(first.ServiceProvider.GetRequiredService<TemplateService>(), first.ServiceProvider.GetRequiredService<TemplateService>());
        Assert.NotSame(first.ServiceProvider.GetRequiredService<TemplateService>(), second.ServiceProvider.GetRequiredService<TemplateService>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<TemplateReviewService>());
    }

    [Fact]
    public void Dashboard_services_resolve_per_scope()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<DashboardService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<DashboardRowsPass>());
    }

    [Fact]
    public void Reminder_services_resolve_per_scope()
    {
        using var provider = BuildProvider(("Secrets:ActiveKeyId", "k1"), ("Secrets:Keys:k1", SecretKeyRing.NewKey()));
        using var scope = provider.CreateScope();

        var settings = scope.ServiceProvider.GetRequiredService<ReminderSettingsService>();

        Assert.Same(settings, scope.ServiceProvider.GetRequiredService<ReminderSettingsService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ReminderService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ReminderRunner>());
    }

    [Fact]
    public void Record_services_resolve_per_scope()
    {
        using var provider = BuildProvider();
        using var first = provider.CreateScope();
        using var second = provider.CreateScope();

        Assert.NotNull(first.ServiceProvider.GetRequiredService<KnowledgeEntryService>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<ReviewService>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<LinkService>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<UserPreferencesService>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<AttachmentService>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<AuditService>());
        Assert.Same(first.ServiceProvider.GetRequiredService<RecordService>(), first.ServiceProvider.GetRequiredService<RecordService>());
        Assert.NotSame(first.ServiceProvider.GetRequiredService<RecordService>(), second.ServiceProvider.GetRequiredService<RecordService>());
    }

    [Fact]
    public void Seeders_resolve_per_scope()
    {
        using var provider = BuildProvider(("Secrets:ActiveKeyId", "k1"), ("Secrets:Keys:k1", SecretKeyRing.NewKey()));
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ReferenceDataSeeder>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<SampleDataSeeder>());
    }

    [Fact]
    public void Every_context_writes_audit_events()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        var options = scope.ServiceProvider.GetRequiredService<VitalsDbContext>().GetService<IDbContextOptions>();

        var interceptors = options.FindExtension<CoreOptionsExtension>()!.Interceptors!;
        Assert.Same(provider.GetRequiredService<AuditInterceptor>(), Assert.Single(interceptors.OfType<AuditInterceptor>()));
    }

    [Fact]
    public void Every_context_writes_the_search_change_feed()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        var options = scope.ServiceProvider.GetRequiredService<VitalsDbContext>().GetService<IDbContextOptions>();

        var interceptors = options.FindExtension<CoreOptionsExtension>()!.Interceptors!;
        Assert.Same(provider.GetRequiredService<SearchChangeInterceptor>(), Assert.Single(interceptors.OfType<SearchChangeInterceptor>()));
    }

    [Fact]
    public void Secret_values_use_the_configured_keys()
    {
        using var provider = BuildProvider(("Secrets:ActiveKeyId", "k1"), ("Secrets:Keys:k1", SecretKeyRing.NewKey()));
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<SecretValueService>());
        Assert.Equal("k1", provider.GetRequiredService<SecretKeyRing>().ActiveKeyId);
    }

    [Fact]
    public void Without_a_key_the_secret_services_cannot_be_made()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        var error = Assert.Throws<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<SecretValueService>());

        Assert.Equal(SecretKeyRing.NotConfiguredMessage, error.Message);
    }
}
