using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Data.Audit;
using Vitals.Data.Knowledge;
using Vitals.Data.Links;
using Vitals.Data.Lookups;
using Vitals.Data.Records;
using Vitals.Data.Reviews;
using Vitals.Data.Settings;
using Vitals.Data.Templates;
using Vitals.Data.Users;

namespace Vitals.Data.Tests.Wiring;

public class DomainServiceRegistrationTests
{
    private static ServiceProvider BuildProvider()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Vitals"] = "Data Source=:memory:" })
            .Build();
        return new ServiceCollection()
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
        Assert.Same(first.ServiceProvider.GetRequiredService<RecordService>(), first.ServiceProvider.GetRequiredService<RecordService>());
        Assert.NotSame(first.ServiceProvider.GetRequiredService<RecordService>(), second.ServiceProvider.GetRequiredService<RecordService>());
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
}
