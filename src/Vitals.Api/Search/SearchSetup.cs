using Microsoft.Extensions.Options;
using Vitals.Api.Hosting;
using Vitals.Core.Search;
using Vitals.Search.Extraction;
using Vitals.Search.Index;

namespace Vitals.Api.Search;

/// <summary>
/// Search (sub-project 4): attachments' text read at upload with the extractors, the one-off pass over older files,
/// this server's index (<see cref="SearchOptions.IndexPath"/>, resolved against the content root as the database is)
/// and its indexer.
/// </summary>
public static class SearchSetup
{
    public static WebApplicationBuilder AddVitalsSearch(this WebApplicationBuilder builder)
    {
        var contentRoot = builder.Environment.ContentRootPath;
        builder.Services.AddOptions<SearchOptions>()
            .BindConfiguration(SearchOptions.Section)
            .PostConfigure(options =>
            {
                if (!string.IsNullOrWhiteSpace(options.IndexPath) && !Path.IsPathRooted(options.IndexPath))
                {
                    options.IndexPath = Path.GetFullPath(Path.Combine(contentRoot, options.IndexPath));
                }
            })
            .ValidateOnStart();
        builder.Services.AddSingleton<IValidateOptions<SearchOptions>, SearchOptionsValidation>();
        builder.Services.AddSingleton<IAttachmentTextExtractor, AttachmentTextExtractor>();
        builder.Services.AddSingleton(services => new SearchIndex(services.GetRequiredService<IOptions<SearchOptions>>().Value.IndexPath));
        builder.Services.AddSingleton<ISearchIndex>(services => services.GetRequiredService<SearchIndex>());
        builder.Services.AddSingleton<SearchIndexer>();
        if (!BuildTimeDocument.IsGenerating)
        {
            builder.Services.AddHostedService<AttachmentTextBackfill>();
            builder.Services.AddHostedService(services => services.GetRequiredService<SearchIndexer>());
        }

        return builder;
    }

    /// <summary>
    /// Creates the index folder when it is missing (for VITALS' own account only, where the system has such
    /// permissions) and checks it before anything is indexed: never the folder that holds VITALS itself, never inside
    /// the web root (whose files are served to anyone, and the index holds every record's and attachment's text), and
    /// writable. A folder that fails stops startup (logged as Critical).
    /// </summary>
    public static void CheckIndexFolder(IServiceProvider services, string contentRoot, string webRoot, ILogger logger)
    {
        var folder = services.GetRequiredService<IOptions<SearchOptions>>().Value.IndexPath;
        var own = $"Set {SearchOptions.Section}:IndexPath to a folder of its own on this server's disk, such as App_Data/search.";
        string? problem = null;
        Exception? error = null;
        try
        {
            var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(contentRoot)) + Path.DirectorySeparatorChar;
            var web = Path.TrimEndingDirectorySeparator(Path.GetFullPath(webRoot)) + Path.DirectorySeparatorChar;
            var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar;
            if (root.StartsWith(full, StringComparison.OrdinalIgnoreCase))
            {
                problem = $"VITALS cannot keep its search index in {folder}: it holds VITALS itself. {own}";
            }
            else if (full.StartsWith(web, StringComparison.OrdinalIgnoreCase))
            {
                problem = $"VITALS cannot keep its search index in {folder}: it is inside the folder VITALS serves its pages from, where anyone could fetch it. {own}";
            }
            else
            {
                if (OperatingSystem.IsWindows())
                {
                    Directory.CreateDirectory(folder);
                }
                else
                {
                    Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                }

                var probe = Path.Combine(folder, $".write-check-{Guid.NewGuid():N}");
                File.WriteAllBytes(probe, []);
                File.Delete(probe);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = ex;
            problem = $"VITALS cannot write its search index to {folder}. {own}";
        }

        if (problem is not null)
        {
            logger.LogCritical(error, "{Problem} VITALS cannot start.", problem);
            throw new InvalidOperationException(problem, error);
        }
    }

    private sealed class SearchOptionsValidation : IValidateOptions<SearchOptions>
    {
        public ValidateOptionsResult Validate(string? name, SearchOptions options) =>
            options.Problems() is { Count: > 0 } problems ? ValidateOptionsResult.Fail(problems) : ValidateOptionsResult.Success;
    }
}
