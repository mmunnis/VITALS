using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Vitals.Api.Tests.Support;

/// <summary>The API in the Testing environment, with a fresh in-memory SQLite database of its own.</summary>
public sealed class VitalsApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
    }
}

public static class FactoryExtensions
{
    /// <summary>A copy of the factory with extra settings (and a database of its own).</summary>
    public static WebApplicationFactory<Program> With(this WebApplicationFactory<Program> factory, params (string Key, string? Value)[] settings) =>
        factory.WithWebHostBuilder(builder =>
        {
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }
        });
}
