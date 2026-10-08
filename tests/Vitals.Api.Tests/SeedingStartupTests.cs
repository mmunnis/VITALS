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
using Vitals.Data.Dashboard;
using Vitals.Data.Seeding;

namespace Vitals.Api.Tests;

public class SeedingStartupTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    /// <summary>The test environment is not Development, so sample data also needs its second switch.</summary>
    private WebApplicationFactory<Program> Seeded(bool sampleData, bool outsideDevelopment = true) =>
        factory.With(
            (StartupWork.ReferenceDataKey, "true"),
            (SampleDataSeeder.EnabledKey, sampleData ? "true" : "false"),
            (StartupWork.SampleDataOutsideDevelopmentKey, outsideDevelopment ? "true" : "false"));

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
            ["Database", "Database server", "Developed System", "Integration", "Interface", "Scheduled Job", "Vended System"],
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
    public async Task Startup_fills_the_dashboards_rows_for_records_saved_before_them_once()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        Directory.CreateDirectory(folder);
        try
        {
            var database = ("ConnectionStrings:Vitals", (string?)$"Data Source={Path.Combine(folder, "vitals.db")};Pooling=False");
            await using (var before = factory.With(database, (StartupWork.ReferenceDataKey, "true"), (SampleDataSeeder.EnabledKey, "true"), (StartupWork.SampleDataOutsideDevelopmentKey, "true")))
            {
                // As a database from before the dashboard has it: records, but no rows and no counter.
                using var scope = before.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<VitalsDbContext>();
                await db.RecordContacts.ExecuteDeleteAsync();
                await db.MissingFields.ExecuteDeleteAsync();
                await db.Counters.Where(c => c.Name == DashboardRowsPass.CounterName).ExecuteDeleteAsync();
            }

            await using var after = factory.With(database);
            using var check = after.Services.CreateScope();
            var filled = check.ServiceProvider.GetRequiredService<VitalsDbContext>();

            Assert.Equal(DashboardRowsPass.Version, (await filled.Counters.SingleAsync(c => c.Name == DashboardRowsPass.CounterName)).Value);
            Assert.Contains("dana.whitfield@riverton.example", await filled.RecordContacts.Select(c => c.Email).ToListAsync());
            Assert.Contains("supportContacts", await filled.MissingFields.Select(m => m.FieldKey).ToListAsync());
            Assert.Equal(0, await check.ServiceProvider.GetRequiredService<DashboardRowsPass>().RunAsync());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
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
            ["Active Directory", "Harbor HR", "Keystone Access", "Permit Portal", "Riverton ERP", "SQLCLUS01"],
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
    public void Sample_data_outside_development_with_both_switches_is_logged_as_a_warning()
    {
        var logs = new LogCollector();

        _ = Seeded(sampleData: true).WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs))).Services;

        Assert.Single(logs.Entries, e => e.Level == LogLevel.Warning
            && e.Category == StartupWork.LoggerName
            && e.Message.StartsWith("Seed:SampleData is on outside Development (Seed:SampleDataOutsideDevelopment).", StringComparison.Ordinal)
            && e.Message.Contains("known secret value", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Outside_development_the_sample_data_needs_its_second_switch()
    {
        var logs = new LogCollector();
        var host = Seeded(sampleData: true, outsideDevelopment: false).WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));

        using var scope = host.Services.CreateScope();

        Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().Records.CountAsync());
        var warning = Assert.Single(logs.Entries, e => e.Level == LogLevel.Warning && e.Category == StartupWork.LoggerName && e.Message.StartsWith("Seed:SampleData is on outside Development", StringComparison.Ordinal));
        Assert.Contains("was not added", warning.Message, StringComparison.Ordinal);
        Assert.Contains(StartupWork.SampleDataOutsideDevelopmentKey, warning.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task In_development_the_sample_data_needs_only_its_own_switch()
    {
        var logs = new LogCollector();
        var host = factory
            .With((StartupWork.ReferenceDataKey, "true"), (SampleDataSeeder.EnabledKey, "true"), ("ConnectionStrings:Vitals", DatabaseSetup.InMemoryConnectionString()))
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.ConfigureLogging(logging => logging.AddProvider(logs));
            });

        using var scope = host.Services.CreateScope();

        Assert.Equal(12, await scope.ServiceProvider.GetRequiredService<VitalsDbContext>().Records.CountAsync());
        Assert.DoesNotContain(logs.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("outside Development", StringComparison.Ordinal));
    }

    [Fact]
    public void A_sample_data_failure_in_development_says_how_to_start_again()
    {
        var logs = new LogCollector();
        var host = factory
            .With((SampleDataSeeder.EnabledKey, "true"), ("ConnectionStrings:Vitals", DatabaseSetup.InMemoryConnectionString()))
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.ConfigureLogging(logging => logging.AddProvider(logs));
            });

        Assert.ThrowsAny<Exception>(() => host.Services);

        var critical = Assert.Single(logs.Entries, e => e.Level == LogLevel.Critical && e.Category == StartupWork.LoggerName);
        Assert.Contains("sample data could not be seeded", critical.Message, StringComparison.Ordinal);
        Assert.Contains("App_Data", critical.Message, StringComparison.Ordinal);
        Assert.Contains("Seed:SampleData=false", critical.Message, StringComparison.Ordinal);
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
