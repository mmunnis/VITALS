using System.Net;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Vitals.Api.Hosting;
using Vitals.Api.Tests.Support;
using Vitals.Data;
using Vitals.Data.Seeding;

namespace Vitals.Api.Tests;

public class SeedingStartupTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    private WebApplicationFactory<Program> Seeded(bool sampleData) =>
        factory.With((StartupWork.ReferenceDataKey, "true"), (SampleDataSeeder.EnabledKey, sampleData ? "true" : "false"));

    private static async Task<JsonArray> ItemsAsync(ApiSession session, string path) =>
        (await (await session.Client.GetAsync(path)).JsonAsync())["items"]!.AsArray();

    [Fact]
    public async Task Startup_seeds_the_reference_data()
    {
        var admin = await ApiSession.AdminAsync(Seeded(sampleData: false));

        var templates = await (await admin.Client.GetAsync("/api/v1/templates")).JsonArrayAsync();
        var linkTypes = await (await admin.Client.GetAsync("/api/v1/lookups/LinkType")).JsonAsync();
        var settings = await (await admin.Client.GetAsync("/api/v1/settings")).JsonAsync();

        Assert.Equal(
            ["Developed System", "Integration", "Interface", "Scheduled Job", "Vended System"],
            templates.Select(t => t!["name"]!.GetValue<string>()));
        Assert.Equal(Vitals.Data.Seeding.SeededTemplates.VendedSystemId, templates.Single(t => t!["name"]!.GetValue<string>() == "Vended System")!.Id());
        Assert.Equal(
            ["Required by", "Integrated with", "Replaces"],
            linkTypes["values"]!.AsArray().Select(v => v!["inverseLabel"]!.GetValue<string>()));
        Assert.Equal(365, settings["defaultReviewCycleDays"]!.GetValue<int>());
        Assert.DoesNotContain(ReferenceDataSeeder.VersionKey, settings.ToJsonString(), StringComparison.OrdinalIgnoreCase);
        Assert.Empty(await ItemsAsync(admin, "/api/v1/systems"));
    }

    [Fact]
    public async Task Without_the_switch_no_sample_data_is_added()
    {
        using var scope = Seeded(sampleData: false).Services.CreateScope();

        Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().Records.CountAsync());
    }

    [Fact]
    public async Task The_sample_systems_can_be_read_through_the_api()
    {
        var admin = await ApiSession.AdminAsync(Seeded(sampleData: true));

        var systems = await ItemsAsync(admin, "/api/v1/systems");
        Assert.Equal(
            ["Active Directory", "Harbor HR", "Keystone Access", "Permit Portal", "Riverton ERP"],
            systems.Select(s => s!["name"]!.GetValue<string>()).Order(StringComparer.Ordinal));

        var harborId = systems.Single(s => s!["name"]!.GetValue<string>() == SampleData.HarborHr)!.Id();
        var harbor = await (await admin.Client.GetAsync($"/api/v1/systems/{harborId}")).JsonAsync();
        Assert.Equal(["serviceNowCi"], harbor["pinnedFields"]!.AsArray().Select(f => f!.GetValue<string>()));
        Assert.Equal("CI0004127", harbor["values"]!["serviceNowCi"]!["externalId"]!.GetValue<string>());
        Assert.Equal(
            ["Nightly roster sync", "Payroll export feed", "SAML sign-in connector"],
            harbor["components"]!.AsArray().Select(c => c!["name"]!.GetValue<string>()).Order(StringComparer.Ordinal));

        var entries = await (await admin.Client.GetAsync($"/api/v1/records/{harborId}/knowledge-entries?includeComponents=true")).JsonArrayAsync();
        Assert.Equal(["KB-0031", "KB-0027", "KB-0024", "KB-0019", "KB-0012", "KB-0008"], entries.Select(e => e!["displayNumber"]!.GetValue<string>()));

        var feedId = harbor["components"]!.AsArray().Single(c => c!["name"]!.GetValue<string>() == SampleData.PayrollExportFeed)!.Id();
        var reveal = await admin.Client.PostAsync($"/api/v1/records/{feedId}/secrets/secrets/{SampleData.SftpSecretId}/reveal", null);
        Assert.Equal(HttpStatusCode.OK, reveal.StatusCode);
        Assert.Equal(SampleData.SftpSecretValue, (await reveal.JsonAsync())["value"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_restart_adds_nothing()
    {
        var connectionString = DatabaseSetup.InMemoryConnectionString();
        var first = Seeded(sampleData: true).With(("ConnectionStrings:Vitals", connectionString));
        using var firstScope = first.Services.CreateScope();
        var db = firstScope.ServiceProvider.GetRequiredService<VitalsDbContext>();
        var counts = (await db.Records.CountAsync(), await db.LookupValues.CountAsync(), await db.AuditEvents.CountAsync());

        var second = Seeded(sampleData: true).With(("ConnectionStrings:Vitals", connectionString));
        using var secondScope = second.Services.CreateScope();
        var again = secondScope.ServiceProvider.GetRequiredService<VitalsDbContext>();

        Assert.Equal(counts, (await again.Records.CountAsync(), await again.LookupValues.CountAsync(), await again.AuditEvents.CountAsync()));
    }

    [Fact]
    public void Sample_data_outside_development_is_logged_as_a_warning()
    {
        var logs = new LogCollector();

        _ = Seeded(sampleData: true).WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs))).Services;

        Assert.Single(logs.Entries, e => e.Level == LogLevel.Warning
            && e.Category == StartupWork.LoggerName
            && e.Message.StartsWith("Seed:SampleData is on outside Development.", StringComparison.Ordinal));
    }

    [Fact]
    public void Only_development_turns_on_the_sample_data()
    {
        var contentRoot = factory.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;

        IConfiguration Read(params string[] files) =>
            files.Aggregate((IConfigurationBuilder)new ConfigurationBuilder(), (builder, file) => builder.AddJsonFile(Path.Combine(contentRoot, file), optional: false)).Build();

        Assert.False(Read("appsettings.json").GetValue<bool>(SampleDataSeeder.EnabledKey));
        Assert.True(Read("appsettings.json", "appsettings.Development.json").GetValue<bool>(SampleDataSeeder.EnabledKey));
        Assert.True(Read("appsettings.json", "appsettings.Development.json").GetValue(StartupWork.ReferenceDataKey, true));
    }
}
