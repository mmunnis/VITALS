using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;
using Vitals.Api.Exports;
using Vitals.Data.Attachments;

namespace Vitals.Api.Hosting;

/// <summary>
/// The Storage settings (spec 4.5): bound from configuration, a relative <c>AttachmentsPath</c> (and
/// <c>BulkExportsPath</c>, sub-project 3) resolved against the
/// content root (the API project folder under <c>dotnet run</c>, as for the SQLite database), and checked when the host
/// starts, so a setting that allows SVG or HTML, or a type VITALS cannot check, stops startup with the reason. Startup
/// also checks that the folder can be written.
/// </summary>
public static class StorageSetup
{
    /// <summary>Room for the multipart boundaries and the part's headers around the file.</summary>
    public const long MultipartAllowanceBytes = 64 * 1024;

    public static WebApplicationBuilder AddVitalsStorage(this WebApplicationBuilder builder)
    {
        var contentRoot = builder.Environment.ContentRootPath;
        builder.Services.AddOptions<StorageOptions>()
            .BindConfiguration(StorageOptions.Section)
            .PostConfigure(options =>
            {
                if (!string.IsNullOrWhiteSpace(options.AttachmentsPath) && !Path.IsPathRooted(options.AttachmentsPath))
                {
                    options.AttachmentsPath = Path.GetFullPath(Path.Combine(contentRoot, options.AttachmentsPath));
                }

                if (!string.IsNullOrWhiteSpace(options.BulkExportsPath) && !Path.IsPathRooted(options.BulkExportsPath))
                {
                    options.BulkExportsPath = Path.GetFullPath(Path.Combine(contentRoot, options.BulkExportsPath));
                }
            })
            .ValidateOnStart();
        builder.Services.AddSingleton<IValidateOptions<StorageOptions>, StorageOptionsValidation>();

        // The only form the API reads is the upload. The limit on each multipart section (the file, or a text value)
        // is the upload's; the framework's own limits on the number and length of values do not apply to multipart forms,
        // so the upload endpoint checks those itself.
        builder.Services.AddOptions<FormOptions>()
            .Configure<IOptions<StorageOptions>>((form, storage) =>
                form.MultipartBodyLengthLimit = storage.Value.MaxAttachmentBytes + MultipartAllowanceBytes);
        return builder;
    }

    /// <summary>
    /// Creates the attachments folder when it is missing and checks that VITALS can write and delete a file there, so a
    /// folder it cannot use stops startup (logged as Critical) instead of failing the first upload.
    /// </summary>
    public static void CheckAttachmentsFolder(IServiceProvider services, ILogger logger)
    {
        var folder = services.GetRequiredService<IOptions<StorageOptions>>().Value.AttachmentsPath;
        try
        {
            Directory.CreateDirectory(folder);
            var probe = Path.Combine(folder, $".write-check-{Guid.NewGuid():N}");
            File.WriteAllBytes(probe, []);
            File.Delete(probe);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            var message = $"VITALS cannot write attachments to {folder}. Set {StorageOptions.Section}:AttachmentsPath to a folder it can write.";
            logger.LogCritical(ex, "{Problem} VITALS cannot start.", message);
            throw new InvalidOperationException(message, ex);
        }
    }

    /// <summary>
    /// Creates the bulk exports folder when it is missing (for VITALS' own account only) and checks, before anything can be
    /// swept there, that it is a folder of its own: not one that holds VITALS itself (the content root), not one inside the
    /// web root (whose files are served to anyone), and holding no files but bulk export
    /// files (so a setting that names App_Data, beside the database, stops startup instead of ever exposing it to the
    /// sweep); and that VITALS can write and delete a file there. What the operating system or a file manager leaves in
    /// a folder (hidden or system files such as .DS_Store, Thumbs.db and desktop.ini) and subfolders don't count; the
    /// sweep never touches them either. A folder that fails stops startup (logged as Critical).
    /// </summary>
    public static void CheckBulkExportsFolder(IServiceProvider services, string contentRoot, string webRoot, ILogger logger)
    {
        var folder = services.GetRequiredService<IOptions<StorageOptions>>().Value.BulkExportsPath;
        var own = $"Set {StorageOptions.Section}:BulkExportsPath to an empty folder of its own, such as App_Data/bulk-exports.";
        string? problem;
        Exception? error = null;
        try
        {
            var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(contentRoot)) + Path.DirectorySeparatorChar;
            var web = Path.TrimEndingDirectorySeparator(Path.GetFullPath(webRoot)) + Path.DirectorySeparatorChar;
            var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar;
            if (root.StartsWith(full, StringComparison.OrdinalIgnoreCase))
            {
                problem = $"VITALS cannot keep bulk exports in {folder}: it holds VITALS itself. {own}";
            }
            else if (full.StartsWith(web, StringComparison.OrdinalIgnoreCase))
            {
                problem = $"VITALS cannot keep bulk exports in {folder}: it is inside the folder VITALS serves its pages from, where anyone could fetch them. {own}";
            }
            else
            {
                // Readable and writable by VITALS' own account only, where the system has such permissions.
                if (OperatingSystem.IsWindows())
                {
                    Directory.CreateDirectory(folder);
                }
                else
                {
                    Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                }

                var foreign = Directory.EnumerateFiles(folder).Select(Path.GetFileName).FirstOrDefault(name => !BulkExports.IsBulkFile(name!) && !IsSystemFile(Path.Combine(folder, name!)));
                if (foreign is not null)
                {
                    problem = $"VITALS cannot keep bulk exports in {folder}: it holds {foreign}, which isn't a bulk export. {own}";
                }
                else
                {
                    var probe = Path.Combine(folder, $"{Guid.NewGuid():N}.zip.part");
                    File.WriteAllBytes(probe, []);
                    File.Delete(probe);
                    problem = null;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = ex;
            problem = $"VITALS cannot write bulk exports to {folder}. Set {StorageOptions.Section}:BulkExportsPath to a folder it can write.";
        }

        if (problem is not null)
        {
            logger.LogCritical(error, "{Problem} VITALS cannot start.", problem);
            throw new InvalidOperationException(problem, error);
        }
    }

    /// <summary>A file the operating system or a file manager keeps in any folder: hidden, a system file, or one of their names.</summary>
    private static bool IsSystemFile(string path)
    {
        var name = Path.GetFileName(path);
        return name.StartsWith('.')
            || name.Equals("Thumbs.db", StringComparison.OrdinalIgnoreCase)
            || name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)
            || (File.GetAttributes(path) & (FileAttributes.Hidden | FileAttributes.System)) != 0;
    }

    private sealed class StorageOptionsValidation : IValidateOptions<StorageOptions>
    {
        public ValidateOptionsResult Validate(string? name, StorageOptions options) =>
            options.Problems() is { Count: > 0 } problems ? ValidateOptionsResult.Fail(problems) : ValidateOptionsResult.Success;
    }
}
