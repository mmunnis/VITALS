using Vitals.Api.Hosting;
using Vitals.Core.Search;
using Vitals.Search.Extraction;

namespace Vitals.Api.Search;

/// <summary>Search (sub-project 4): attachments' text read at upload with the extractors, and the one-off pass over older files.</summary>
public static class SearchSetup
{
    public static WebApplicationBuilder AddVitalsSearch(this WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton<IAttachmentTextExtractor, AttachmentTextExtractor>();
        if (!BuildTimeDocument.IsGenerating)
        {
            builder.Services.AddHostedService<AttachmentTextBackfill>();
        }

        return builder;
    }
}
