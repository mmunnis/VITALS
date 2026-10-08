using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Api.Search;
using Vitals.Core.Fields;
using Vitals.Core.Search;
using Vitals.Data;
using Vitals.Data.Search;
using Vitals.Search.Index;
using Vitals.Search.Query;

namespace Vitals.Api.Endpoints;

/// <summary>
/// Search (sub-project 4 spec 4a): <c>GET search</c> and <c>GET search/quick</c> for everyone who can read, answered
/// from this server's own index, and <c>POST search/rebuild</c> for Administrators, which asks every server to rebuild
/// its index (raising the shared rebuild generation, audited as a setting change). Searches have a rate limit of their
/// own (<c>Api:Limits:SearchRequestsPerWindow</c>).
/// </summary>
public static class SearchEndpoints
{
    public const string SearchName = "Search";

    /// <summary>The most values one filter takes.</summary>
    public const int MaxFilterValues = 50;

    private static readonly IReadOnlyDictionary<string, SearchHitKind> Kinds =
        Enum.GetValues<SearchHitKind>().ToDictionary(k => JsonNamingPolicy.CamelCase.ConvertName(k.ToString()), k => k, StringComparer.OrdinalIgnoreCase);

    /// <summary>The orders <c>sort</c> takes: <c>best</c> (the default), <c>newest</c> and <c>system</c>.</summary>
    private static readonly IReadOnlyDictionary<string, SearchSort> Sorts =
        Enum.GetValues<SearchSort>().ToDictionary(s => JsonNamingPolicy.CamelCase.ConvertName(s.ToString()), s => s, StringComparer.OrdinalIgnoreCase);

    public static RouteGroupBuilder MapSearchEndpoints(this RouteGroupBuilder api)
    {
        var search = api.MapGroup("/search").WithTags("Search");

        search.MapGet("", async (
                    ISearchIndex index,
                    VitalsDbContext db,
                    CancellationToken cancellationToken,
                    string? q = null,
                    string[]? kind = null,
                    string[]? type = null,
                    [FromQuery(Name = "class")] string[]? classes = null,
                    string[]? template = null,
                    string[]? owner = null,
                    string[]? environment = null,
                    bool archived = false,
                    string? sort = null,
                    int page = 1,
                    int pageSize = 25) =>
                {
                    var errors = new List<FieldError>();
                    CheckQuery(q, errors);
                    if (!Sorts.TryGetValue(string.IsNullOrWhiteSpace(sort) ? "best" : sort, out var order))
                    {
                        errors.Add(new FieldError("sort", $"Use {string.Join(", ", Sorts.Keys.SkipLast(1))} or {Sorts.Keys.Last()}."));
                    }

                    if (page < 1)
                    {
                        errors.Add(new FieldError("page", "Use a page number of 1 or more."));
                    }

                    if (pageSize is < 1 or > SearchRequest.MaxPageSize)
                    {
                        errors.Add(new FieldError("pageSize", $"Use a page size from 1 to {SearchRequest.MaxPageSize}."));
                    }
                    else if (page >= 1 && (long)page * pageSize > SearchRequest.MaxResults)
                    {
                        errors.Add(new FieldError("page", string.Create(CultureInfo.InvariantCulture, $"Only the first {SearchRequest.MaxResults:N0} results can be paged through. Narrow the search.")));
                    }

                    var kinds = Values("kind", kind, errors).Select(k => Kinds.TryGetValue(k, out var known) ? known : (SearchHitKind?)null).ToList();
                    if (kinds.Contains(null))
                    {
                        errors.Add(new FieldError("kind", $"Use {string.Join(", ", Kinds.Keys.SkipLast(1))} or {Kinds.Keys.Last()}."));
                    }

                    var templates = Values("template", template, errors).Select(t => Guid.TryParse(t, out var id) ? id : (Guid?)null).ToList();
                    if (templates.Contains(null))
                    {
                        errors.Add(new FieldError("template", "Use the ids of templates."));
                    }

                    var request = new SearchRequest
                    {
                        Query = q,
                        Kinds = [.. kinds.OfType<SearchHitKind>()],
                        Types = Values("type", type, errors),
                        Classes = Values("class", classes, errors),
                        Templates = [.. templates.OfType<Guid>()],
                        Owners = Values("owner", owner, errors),
                        Environments = Values("environment", environment, errors),
                        IncludeArchived = archived,
                        Sort = order,
                        Page = page,
                        PageSize = pageSize,
                    };
                    if (errors.Count > 0)
                    {
                        return ApiResults.ValidationProblem(errors);
                    }

                    var started = Stopwatch.GetTimestamp();
                    var results = index.Search(request);
                    var tookMs = TookMs(started);
                    var labels = await SearchLabels.LoadAsync(db, cancellationToken);
                    return TypedResults.Ok(new SearchResponse(
                        [.. results.Hits.Select(h => SearchHitResponse.From(h, labels))],
                        results.Total,
                        page,
                        pageSize,
                        labels.Counts(results.Counts),
                        results.Rebuilding,
                        results.IgnoredWords,
                        tookMs));
                })
            .WithMetadata(new SearchRateLimit())
            .Produces<SearchResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .WithName(SearchName)
            .WithSummary("Searches every system, component, field value, knowledge entry and attachment, best match first. q: words (typos and partial words forgiven from 4 letters), \"quoted phrases\" and -excluded words, at most 200 characters; host names (or their first label, with a digit), IP addresses, KB numbers and thumbprints are matched exactly, first. Filters (each may repeat; any of its values, all filters together): kind (system, component, field, knowledgeEntry, attachment), type, class, template (ids), owner, environment; archived=true includes archived records. sort: best (the default), newest or system (the system's name), each best match first among equals. Counts per filter value, rebuilding when this server's index is being rebuilt, and tookMs.");

        search.MapGet("/quick", async (ISearchIndex index, VitalsDbContext db, CancellationToken cancellationToken, string? q = null) =>
                {
                    var errors = new List<FieldError>();
                    CheckQuery(q, errors);
                    if (errors.Count > 0)
                    {
                        return ApiResults.ValidationProblem(errors);
                    }

                    var started = Stopwatch.GetTimestamp();
                    var quick = index.Quick(q);
                    var tookMs = TookMs(started);
                    var labels = await SearchLabels.LoadAsync(db, cancellationToken);
                    return TypedResults.Ok(new QuickSearchResponse(
                        [.. quick.Records.Select(h => SearchHitResponse.From(h, labels))],
                        [.. quick.Knowledge.Select(h => SearchHitResponse.From(h, labels))],
                        [.. quick.Hosts.Select(h => new QuickHostResponse(h.Host, SearchHitResponse.From(h.Hit, labels)))],
                        [.. quick.Attachments.Select(h => SearchHitResponse.From(h, labels))],
                        quick.Rebuilding,
                        quick.Total,
                        quick.RecordsTotal,
                        quick.KnowledgeTotal,
                        quick.AttachmentsTotal,
                        tookMs));
                })
            .WithMetadata(new SearchRateLimit())
            .Produces<QuickSearchResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .WithName("QuickSearch")
            .WithSummary("The top bar's quick results: up to 3 systems and components, knowledge entries, hosts (host names and addresses starting with a one-word q) and attachments; archived records are left out. total is how many hits GET search has for q, each group's total how many it has, and tookMs how long this server's index took.");

        search.MapPost("/rebuild", async (SearchFeed feed, CancellationToken cancellationToken) =>
                TypedResults.Accepted((string?)null, new SearchRebuildResponse(await feed.RaiseGenerationAsync(cancellationToken))))
            .RequireAuthorization(Policies.CanAdminister)
            .Produces<SearchRebuildResponse>(StatusCodes.Status202Accepted)
            .WithName("RebuildSearch")
            .WithSummary("Asks every server to rebuild its search index from the database (each does within a few seconds, then catches up). Searches meanwhile answer from what is there and say rebuilding.");

        return api;
    }

    /// <summary>The milliseconds since <paramref name="started"/>, rounded up.</summary>
    private static int TookMs(long started) => (int)Math.Ceiling(Stopwatch.GetElapsedTime(started).TotalMilliseconds);

    private static void CheckQuery(string? q, List<FieldError> errors)
    {
        if (q?.Length > SearchQueryParser.MaxLength)
        {
            errors.Add(new FieldError("q", $"Use at most {SearchQueryParser.MaxLength} characters."));
        }
    }

    /// <summary>A filter's values, trimmed, blanks dropped; at most <see cref="MaxFilterValues"/>, each at most 200 characters.</summary>
    private static List<string> Values(string name, string[]? values, List<FieldError> errors)
    {
        var kept = (values ?? []).Select(v => v?.Trim() ?? string.Empty).Where(v => v.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (kept.Count > MaxFilterValues)
        {
            errors.Add(new FieldError(name, $"Use at most {MaxFilterValues} values."));
        }
        else if (kept.Any(v => v.Length > 200))
        {
            errors.Add(new FieldError(name, "Use at most 200 characters a value."));
        }

        return kept;
    }
}
