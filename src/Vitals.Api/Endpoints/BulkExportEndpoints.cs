using System.Globalization;
using System.Security.Claims;
using System.Text.Json.Nodes;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Exports;
using Vitals.Api.Http;
using Vitals.Core.Export;
using Vitals.Core.Fields;
using Vitals.Data;
using Vitals.Data.Entities;
using Vitals.Data.Export;

namespace Vitals.Api.Endpoints;

/// <summary>
/// Bulk export (sub-project 3 spec 3c, 4, 5, 9): <c>POST exports/bulk</c> asks for one, of the systems a person chose
/// (anyone who can read them) or of every system (Administrators), and puts it in line (a 202 with where to follow it; a
/// 409 naming the person's own when they already have one waiting or running; a 503 when the line is full).
/// <c>GET exports/bulk/{id}</c> and <c>GET exports/bulk/latest</c> say how the person's own is going, and
/// <c>GET exports/bulk/{id}/file</c> sends its finished .zip once, then removes it: a job is only ever its owner's.
/// Asking and downloading are audited (<c>BulkExport</c>: Create, then Export), and so is each system exported. The
/// line is in the database (<see cref="BulkExportQueue"/>), so any server answers for any job, and any server's worker
/// may run it (the multi-server spec, 3.3).
/// </summary>
public static class BulkExportEndpoints
{
    public const string ActiveTitle = "You already have a bulk export waiting or running. Wait for it to finish, then start another.";

    public const string LineFullTitle = "Too many bulk exports are waiting. Try again in a few minutes.";

    public const string EveryTitle = "Only Administrators can export every system. Choose the systems to export on the Systems list.";

    public const string MissingTitle = "This bulk export doesn't exist. Start a new one.";

    public const string NotReadyTitle = "This bulk export's file isn't ready yet.";

    public const string GoneTitle = "This bulk export's file is no longer kept. Start a new one.";

    public const string FailedTitle = "This bulk export stopped before its file was made. Start a new one.";

    /// <summary>The largest request body a bulk export takes: 1,000 ids, with room to spare.</summary>
    public const long MaxRequestBytes = 64 * 1024;

    public const string UnknownOptionMessage = "This isn't a bulk export option. Use format, systemIds or includeArchived.";

    public const string NoSystemsMessage = "Choose at least one system.";

    public const string ArchivedWithChosenMessage = "includeArchived is for an export of every system. Chosen systems are exported whether they are archived or not.";

    /// <summary>The most systems one bulk export of chosen systems can hold.</summary>
    public const int MaxSystems = 1000;

    /// <summary>The 409's member naming the person's bulk export that waits or runs.</summary>
    public const string ActiveJobExtension = "activeJobId";

    public static RouteGroupBuilder MapBulkExportEndpoints(this RouteGroupBuilder api)
    {
        var bulk = api.MapGroup("/exports/bulk").WithTags("Exports").RequireAuthorization(Policies.CanRead);

        bulk.MapPost("", async (StartBulkExportRequest request, BulkExportQueue jobs, BulkExportWorker worker, ExportBuilder builder, ICurrentUser user, ClaimsPrincipal principal, HttpContext context, CancellationToken cancellationToken) =>
            {
                var errors = (request.Unknown ?? []).Keys.Select(name => new FieldError(name, UnknownOptionMessage)).ToList();
                var format = ExportFormats.Parse(request.Format);
                if (format is null)
                {
                    errors.Insert(0, new FieldError("format", $"Choose a format: {string.Join(", ", ExportFormats.Names)}."));
                }

                var ids = request.SystemIds?.Distinct().ToList();
                if (ids is { Count: 0 })
                {
                    errors.Add(new FieldError("systemIds", NoSystemsMessage));
                }
                else if (ids is { Count: > MaxSystems })
                {
                    errors.Add(new FieldError("systemIds", $"Choose at most {MaxSystems.ToString("N0", CultureInfo.InvariantCulture)} systems for one bulk export."));
                }

                if (ids is not null && request.IncludeArchived)
                {
                    errors.Add(new FieldError("includeArchived", ArchivedWithChosenMessage));
                }

                if (errors.Count > 0)
                {
                    return ApiResults.ValidationProblem(errors);
                }

                // Every system is for Administrators; chosen systems are for anyone who can read them, and every
                // signed-in role reads every system.
                if (ids is null && !principal.IsInRole(Roles.Administrator))
                {
                    return TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden, title: EveryTitle);
                }

                IReadOnlyList<ChosenSystem>? chosen = null;
                if (ids is not null)
                {
                    var found = await builder.SystemsAsync(ids, cancellationToken);
                    var missing = ids.Count - found.Count;
                    if (missing > 0)
                    {
                        return ApiResults.ValidationProblem([new FieldError("systemIds", $"{(missing == 1 ? "1 of these isn't a system" : $"{missing.ToString("N0", CultureInfo.InvariantCulture)} of these aren't systems")} in VITALS: deleted since it was chosen, or not a system. Choose the systems again.")]);
                    }

                    chosen = [.. found.Select(s => new ChosenSystem(s.Id, s.Name))];
                }

                // Recorded in the same transaction as the job: a request that can't be audited doesn't happen.
                var start = await jobs.StartAsync(format!.Value, request.IncludeArchived, chosen, user.UserId!.Value, user.DisplayName, (started, cancel) =>
                {
                    var changes = new JsonObject { ["format"] = ExportFormats.Name(started.Format) };
                    if (started.Chosen is { } systems)
                    {
                        changes["systemIds"] = new JsonArray([.. systems.Select(s => JsonValue.Create(s.Id.ToString()))]);
                    }
                    else
                    {
                        changes["includeArchived"] = started.IncludeArchived;
                    }

                    return builder.AuditBulkAsync(started.Id, AuditAction.Create, changes, cancel);
                }, cancellationToken);
                if (start.LineFull)
                {
                    context.Response.Headers.RetryAfter = "60";
                    return TypedResults.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: LineFullTitle);
                }

                if (start.Started is not { } started)
                {
                    return TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: ActiveTitle, extensions: new Dictionary<string, object?> { [ActiveJobExtension] = start.Active!.Id });
                }

                worker.Wake();
                var queued = await jobs.FindAsync(started.Id, cancellationToken) ?? started;
                return TypedResults.Accepted($"/api/v1/exports/bulk/{started.Id}", BulkExportResponse.From(queued, await jobs.PlaceInLineAsync(queued, cancellationToken)));
            })
            .WithMetadata(new BodySizeLimit(MaxRequestBytes, RequestLimits.TooLargeTitle(MaxRequestBytes)))
            .Produces<BulkExportResponse>(StatusCodes.Status202Accepted)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .WithName("StartBulkExport")
            .WithSummary("Asks for a bulk export in one format (html, pdf, docx, md or json): of the chosen systems (systemIds, 1 to 1,000 ids of systems, archived or not), for anyone who can read them; or, without systemIds, of every system (archived ones too when includeArchived is true), for Administrators only. Each system comes with its components and knowledge entries; attachments and sensitive fields are always left out. It waits its turn and runs in the background: follow it at the Location. Each person has one waiting or running at a time (a 409 names it, activeJobId), and a full line is a 503. Asking is recorded in the audit log.");

        bulk.MapGet("/latest", async (BulkExportQueue jobs, ICurrentUser user, CancellationToken cancellationToken) =>
                TypedResults.Ok(new LatestBulkExportResponse(await jobs.LatestAsync(user.UserId!.Value, cancellationToken) is { } job ? BulkExportResponse.From(job, await jobs.PlaceInLineAsync(job, cancellationToken)) : null)))
            .Produces<LatestBulkExportResponse>()
            .WithName("GetLatestBulkExport")
            .WithSummary("Your newest bulk export of the last week (waiting, running, ready, failed or removed), or null: what the Systems list shows. Only your own.");

        bulk.MapGet("/{id:guid}", async (Guid id, BulkExportQueue jobs, ICurrentUser user, CancellationToken cancellationToken) =>
                await jobs.GetAsync(id, user.UserId!.Value, cancellationToken) is { } job
                    ? (IResult)TypedResults.Ok(BulkExportResponse.From(job, await jobs.PlaceInLineAsync(job, cancellationToken)))
                    : TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: MissingTitle))
            .Produces<BulkExportResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetBulkExport")
            .WithSummary("Your bulk export: waiting (placeInLine, 1 when it is next), running (done of total systems, and the one now), ready (its file, size and what is in it, and when it is removed), failed (failedBecause: system, at the system in current; storage, the .zip couldn't be written; start, the systems couldn't be read or your account is no longer active; size, the .zip grew past Storage:MaxBulkExportBytes at the system in current) or removed (removedBecause: downloaded, expired a day after it finished, or replaced by your next one). Someone else's is a 404.");

        bulk.MapGet("/{id:guid}/file", async Task<IResult> (Guid id, BulkExportQueue jobs, IServiceScopeFactory scopes, ExportBuilder builder, ICurrentUser user, HttpContext context, CancellationToken cancellationToken) =>
            {
                var job = await jobs.GetAsync(id, user.UserId!.Value, cancellationToken);
                if (job is not { State: BulkExportState.Ready })
                {
                    return job switch
                    {
                        null => TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: MissingTitle),
                        { IsActive: true } => TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: NotReadyTitle),
                        { State: BulkExportState.Failed } => TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: FailedTitle),
                        _ => TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: GoneTitle),
                    };
                }

                // Opened before anything is recorded: a file whose chunks have gone is a 404. It is read from the
                // database a chunk at a time, whichever server made it; a file removed while it is sent keeps its chunks
                // for an hour, so the download finishes.
                if (await jobs.OpenFileAsync(job, cancellationToken) is not { } stream)
                {
                    return TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: GoneTitle);
                }

                try
                {
                    var changes = new JsonObject { ["format"] = ExportFormats.Name(job.Format) };
                    if (job.Chosen is null)
                    {
                        changes["includeArchived"] = job.IncludeArchived;
                    }

                    changes["systems"] = job.SystemFiles;
                    changes["fileName"] = job.FileName;
                    await builder.AuditBulkAsync(id, AuditAction.Export, changes, cancellationToken);
                }
                catch
                {
                    await stream.DisposeAsync();
                    throw;
                }

                // Sent once: the file is removed when the download has gone through (an interrupted one can be tried
                // again). By then the request's own services may be gone, so in a scope of its own.
                var attempt = job.Attempt;
                context.Response.OnCompleted(async () =>
                {
                    if (!context.RequestAborted.IsCancellationRequested)
                    {
                        await using var scope = scopes.CreateAsyncScope();
                        await scope.ServiceProvider.GetRequiredService<BulkExportQueue>().DownloadedAsync(id, attempt, CancellationToken.None);
                    }
                });
                context.Response.Headers.CacheControl = "no-store";
                context.Response.Headers["Cross-Origin-Resource-Policy"] = "same-origin";
                return TypedResults.File(stream, "application/zip", job.FileName);
            })
            .Produces<Stream>(StatusCodes.Status200OK, "application/zip")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("DownloadBulkExport")
            .WithSummary("Your finished bulk export, vitals-export-{day}.zip: a file for each system, vitals-export.json (each system's vitals.export/v1 envelope) and README.txt (which systems, and any chosen one deleted meanwhile). It is sent once and removed after the download, never cached; the download is recorded in the audit log. Someone else's is a 404.");

        return api;
    }
}
