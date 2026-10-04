using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Vitals.Core.Fields;
using Vitals.Core.Records;
using Vitals.Core.Templates;
using Vitals.Data.Lookups;
using Vitals.Data.Reviews;
using Vitals.Data.Settings;
using Vitals.Data.Templates;

namespace Vitals.Data;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the DbContext (provider from Database:Provider, connection string ConnectionStrings:Vitals),
    /// the Core services, the domain services, <see cref="TimeProvider.System"/> and <see cref="SystemUser"/> as the acting user.
    /// Configuration is read when the first DbContext is created, so values added after this call still apply.
    /// Register your own FieldTypeRegistry, TimeProvider or ICurrentUser before calling this to replace the defaults.
    /// </summary>
    public static IServiceCollection AddVitalsData(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<VitalsDbContext>(options => VitalsDbOptions.Configure(
            options,
            VitalsDbOptions.ReadProvider(configuration),
            VitalsDbOptions.ReadConnectionString(configuration)));

        services.TryAddSingleton(_ => FieldTypeRegistry.CreateDefault());
        services.TryAddSingleton<TemplateDefinitionValidator>();
        services.TryAddSingleton<DocumentProcessor>();
        services.TryAddSingleton<RecordProjector>();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<ICurrentUser>(SystemUser.Instance);
        services.AddLogging();

        services.TryAddScoped<ReviewScheduleService>();
        services.TryAddScoped<LookupService>();
        services.TryAddScoped<SettingsService>();
        services.TryAddScoped<TemplateService>();
        return services;
    }
}
