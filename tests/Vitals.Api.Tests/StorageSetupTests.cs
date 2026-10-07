using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Vitals.Api.Hosting;
using Vitals.Api.Http;
using Vitals.Api.Tests.Support;
using Vitals.Data.Attachments;

namespace Vitals.Api.Tests;

public class StorageSetupTests(VitalsApiFactory factory) : IClassFixture<VitalsApiFactory>
{
    [Fact]
    public void Test_hosts_keep_attachments_in_the_factorys_temporary_folder_which_startup_creates()
    {
        var options = factory.Services.GetRequiredService<IOptions<StorageOptions>>().Value;

        Assert.Equal(factory.AttachmentsPath, options.AttachmentsPath);
        Assert.Equal(25 * 1024 * 1024, options.MaxAttachmentBytes);
        Assert.True(Directory.Exists(factory.AttachmentsPath));
        Assert.Empty(Directory.GetFileSystemEntries(factory.AttachmentsPath));
    }

    [Fact]
    public void A_relative_folder_is_resolved_against_the_content_root()
    {
        var contentRoot = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = Path.GetTempPath(), EnvironmentName = "Testing" });
        builder.Environment.ContentRootPath = contentRoot;
        builder.Configuration["Storage:AttachmentsPath"] = "App_Data/attachments";
        builder.AddVitalsStorage();
        using var services = builder.Services.BuildServiceProvider();

        var options = services.GetRequiredService<IOptions<StorageOptions>>().Value;

        Assert.Equal(Path.Combine(contentRoot, "App_Data", "attachments"), options.AttachmentsPath);
        Assert.False(Directory.Exists(contentRoot));
    }

    [Fact]
    public void An_attachments_folder_that_cannot_be_written_stops_startup()
    {
        // Root can write anywhere, so a folder without write permission stops nothing.
        if (OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess)
        {
            return;
        }

        var locked = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        Directory.CreateDirectory(locked);
        File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            var logs = new LogCollector();
            var host = factory.With(("Storage:AttachmentsPath", Path.Combine(locked, "attachments")))
                .WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));

            var error = Assert.Throws<InvalidOperationException>(() => host.CreateClient());

            Assert.Equal($"VITALS cannot write attachments to {Path.Combine(locked, "attachments")}. Set Storage:AttachmentsPath to a folder it can write.", error.Message);
            Assert.Single(logs.Entries, e => e.Level == LogLevel.Critical && e.Category == StartupWork.LoggerName);
        }
        finally
        {
            File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            Directory.Delete(locked, recursive: true);
        }
    }

    [Fact]
    public void Test_hosts_keep_bulk_exports_in_a_temporary_folder_of_their_own_which_startup_creates()
    {
        var options = factory.Services.GetRequiredService<IOptions<StorageOptions>>().Value;

        Assert.Equal(factory.BulkExportsPath, options.BulkExportsPath);
        Assert.True(Directory.Exists(factory.BulkExportsPath));
        Assert.Empty(Directory.GetFileSystemEntries(factory.BulkExportsPath));
    }

    [Fact]
    public void A_bulk_exports_folder_that_holds_anything_else_stops_startup_before_anything_is_swept()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, "vitals.dev.db"), [1]);
        try
        {
            var logs = new LogCollector();
            var host = factory.With(("Storage:BulkExportsPath", folder)).WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));

            var error = Assert.Throws<InvalidOperationException>(() => host.CreateClient());

            Assert.Equal($"VITALS cannot keep bulk exports in {folder}: it holds vitals.dev.db, which isn't a bulk export. Set Storage:BulkExportsPath to an empty folder of its own, such as App_Data/bulk-exports.", error.Message);
            Assert.Single(logs.Entries, e => e.Level == LogLevel.Critical && e.Category == StartupWork.LoggerName);
            Assert.True(File.Exists(Path.Combine(folder, "vitals.dev.db")));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void What_the_operating_system_leaves_in_the_bulk_exports_folder_is_no_reason_to_stop()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"vitals-test-{Guid.CreateVersion7():N}");
        Directory.CreateDirectory(Path.Combine(folder, "backup"));
        foreach (var name in new[] { ".DS_Store", "Thumbs.db", "desktop.ini" })
        {
            File.WriteAllBytes(Path.Combine(folder, name), [1]);
        }

        try
        {
            var host = factory.With(("Storage:BulkExportsPath", folder));

            using var client = host.CreateClient();

            Assert.Equal(4, Directory.GetFileSystemEntries(folder).Length);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_bulk_exports_folder_that_holds_vitals_itself_stops_startup()
    {
        var contentRoot = factory.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;
        var host = factory.With(("Storage:BulkExportsPath", contentRoot));

        var error = Assert.Throws<InvalidOperationException>(() => host.CreateClient());

        Assert.Equal($"VITALS cannot keep bulk exports in {contentRoot}: it holds VITALS itself. Set Storage:BulkExportsPath to an empty folder of its own, such as App_Data/bulk-exports.", error.Message);
    }

    [Fact]
    public void A_bulk_exports_folder_inside_the_web_root_stops_startup()
    {
        var environment = factory.Services.GetRequiredService<IWebHostEnvironment>();
        var folder = Path.Combine(environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot"), "bulk-exports");
        var host = factory.With(("Storage:BulkExportsPath", folder));

        var error = Assert.Throws<InvalidOperationException>(() => host.CreateClient());

        Assert.Equal($"VITALS cannot keep bulk exports in {folder}: it is inside the folder VITALS serves its pages from, where anyone could fetch them. Set Storage:BulkExportsPath to an empty folder of its own, such as App_Data/bulk-exports.", error.Message);
        Assert.False(Directory.Exists(folder));
    }

    [Fact]
    public void The_attachments_folder_is_not_a_bulk_exports_folder()
    {
        var host = factory.With(("Storage:BulkExportsPath", factory.AttachmentsPath));

        var error = Assert.ThrowsAny<OptionsValidationException>(() => host.CreateClient());

        Assert.Contains("Storage:BulkExportsPath must be a folder of its own, not the attachments folder or a folder inside or around it.", error.Failures);
    }

    [Fact]
    public void Allowed_types_come_from_configuration()
    {
        var host = factory.With(("Storage:AllowedExtensions:0", "pdf"), ("Storage:AllowedExtensions:1", ".PNG"), ("Storage:MaxAttachmentBytes", "1048576"));

        var options = host.Services.GetRequiredService<IOptions<StorageOptions>>().Value;

        Assert.Equal(["pdf", "png"], options.Extensions);
        Assert.Equal("1 MB", options.MaxSizeText);
    }

    [Theory]
    [InlineData("Storage:AllowedExtensions:0", "svg", "Storage:AllowedExtensions may not include svg: files of that type can run scripts in a browser.")]
    [InlineData("Storage:AllowedExtensions:0", "dwg", "Storage:AllowedExtensions includes dwg, which VITALS cannot check.")]
    [InlineData("Storage:MaxAttachmentBytes", "0", "Storage:MaxAttachmentBytes must be from 1 to 1073741824.")]
    public void Settings_that_are_unsafe_or_unusable_stop_startup(string key, string value, string message)
    {
        var error = Assert.Throws<OptionsValidationException>(() => factory.With((key, value)).CreateClient());

        Assert.Contains(error.Failures, failure => failure.StartsWith(message, StringComparison.Ordinal));
    }

    [Fact]
    public void An_endpoint_with_its_own_body_limit_uses_it_and_its_title()
    {
        var upload = new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(new BodySizeLimit(26_279_936, "The file is larger than the limit of 25 MB.")), "upload");
        var other = new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(), "other");

        Assert.Equal((26_279_936L, "The file is larger than the limit of 25 MB."), RequestLimits.LimitFor(upload, 4_194_304));
        Assert.Equal((4_194_304L, "The request is larger than the limit of 4,096 KB."), RequestLimits.LimitFor(other, 4_194_304));
        Assert.Equal((4_194_304L, "The request is larger than the limit of 4,096 KB."), RequestLimits.LimitFor(null, 4_194_304));
    }
}
