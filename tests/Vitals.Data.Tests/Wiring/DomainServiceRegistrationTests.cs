using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Data.Lookups;
using Vitals.Data.Reviews;
using Vitals.Data.Settings;
using Vitals.Data.Templates;

namespace Vitals.Data.Tests.Wiring;

public class DomainServiceRegistrationTests
{
    [Fact]
    public void Domain_services_resolve_per_scope()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Vitals"] = "Data Source=:memory:" })
            .Build();
        using var provider = new ServiceCollection()
            .AddVitalsData(configuration)
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        using var first = provider.CreateScope();
        using var second = provider.CreateScope();

        Assert.NotNull(first.ServiceProvider.GetRequiredService<LookupService>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<SettingsService>());
        Assert.NotNull(first.ServiceProvider.GetRequiredService<ReviewScheduleService>());
        Assert.Same(first.ServiceProvider.GetRequiredService<TemplateService>(), first.ServiceProvider.GetRequiredService<TemplateService>());
        Assert.NotSame(first.ServiceProvider.GetRequiredService<TemplateService>(), second.ServiceProvider.GetRequiredService<TemplateService>());
    }
}
