using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;

namespace Vitals.Api.Tests;

public class HostingStartupTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public void HostArguments_prevent_hosting_startup_only_while_the_openapi_document_is_generated()
    {
        Assert.Equal(["--urls=http://localhost:1", "--preventHostingStartup=true"], BuildTimeDocument.HostArguments(["--urls=http://localhost:1"], isGenerating: true));
        Assert.Equal(["--urls=http://localhost:1"], BuildTimeDocument.HostArguments(["--urls=http://localhost:1"], isGenerating: false));
    }

    /// <summary>
    /// The launch profiles turn on SpaProxy, and its settings (spa.proxy.json) are copied next to the tests. A test host
    /// must never start the Angular dev server, even in Development with SpaProxy named.
    /// </summary>
    [Fact]
    public void Test_hosts_never_start_the_angular_dev_server()
    {
        var development = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:Vitals", DatabaseSetup.InMemoryConnectionString());
            builder.UseSetting(WebHostDefaults.HostingStartupAssembliesKey, "Microsoft.AspNetCore.SpaProxy");
        });

        var filters = development.Services.GetServices<IStartupFilter>().Select(f => f.GetType().FullName);
        var configuration = development.Services.GetRequiredService<IConfiguration>();

        // The host did see SpaProxy named (so this is not passing because the setting never arrived) and was told not to run it.
        Assert.Equal("Microsoft.AspNetCore.SpaProxy", configuration[WebHostDefaults.HostingStartupAssembliesKey]);
        Assert.Equal("true", configuration[WebHostDefaults.PreventHostingStartupKey]);
        Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "spa.proxy.json")));
        Assert.DoesNotContain("Microsoft.AspNetCore.SpaProxy.SpaProxyStartupFilter", filters);
    }
}
