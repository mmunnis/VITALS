using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;
using Vitals.Data.Attachments;

namespace Vitals.Api.Hosting;

/// <summary>
/// The Storage settings (spec 4.5): bound from configuration, a relative <c>AttachmentsPath</c> resolved against the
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

    private sealed class StorageOptionsValidation : IValidateOptions<StorageOptions>
    {
        public ValidateOptionsResult Validate(string? name, StorageOptions options) =>
            options.Problems() is { Count: > 0 } problems ? ValidateOptionsResult.Fail(problems) : ValidateOptionsResult.Success;
    }
}
