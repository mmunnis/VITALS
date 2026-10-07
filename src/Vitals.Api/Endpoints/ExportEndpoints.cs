using Vitals.Api.Contracts;
using Vitals.Api.Http;
using Vitals.Core.Export;
using Vitals.Core.Fields;
using Vitals.Data.Export;
using Vitals.Data.Settings;
using Vitals.Export;
using Vitals.Export.Json;
using Vitals.Export.OnCall;

namespace Vitals.Api.Endpoints;

/// <summary>
/// Exports (sub-project 3 spec 4). Anyone who can read a record can export it, or its on-call summary. An export is
/// made on demand from the record as it is now, in the stored export theme, sent as an attachment with a safe name,
/// never cached and never stored; an <c>Export</c> audit event records who exported what, how. It is a POST, so it
/// passes the antiforgery check and shares the rate limit of changes. A file that can't be made is logged and answered
/// with a 500 whose title says to try again.
/// </summary>
public static class ExportEndpoints
{
    public const string RenderFailedTitle = "The export couldn’t be made. Try again; if it fails again, try another format.";

    public const string SchemaContentType = "application/schema+json";

    public const string UnknownOptionMessage = "This isn't an export option. Use format, includeComponents, includeKnowledge, includeAttachments or includeSensitive.";

    public const string OnCallUnknownOptionMessage = "This isn't an on-call summary option. Use format.";

    public static RouteGroupBuilder MapExportEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/records/{id:guid}/export", async (Guid id, ExportRequest request, ExportBuilder builder, ExportThemeService themes, IExportRenderer renderer, ILoggerFactory logs, HttpResponse response, CancellationToken cancellationToken) =>
            {
                var errors = (request.Unknown ?? []).Keys.Select(name => new FieldError(name, UnknownOptionMessage)).ToList();
                var format = ExportFormats.Parse(request.Format);
                if (format is null)
                {
                    errors.Insert(0, new FieldError("format", $"Choose a format: {string.Join(", ", ExportFormats.Names)}."));
                }

                if (errors.Count > 0)
                {
                    return ApiResults.ValidationProblem(errors);
                }

                var options = new ExportOptions(format!.Value, request.IncludeComponents, request.IncludeKnowledge, request.IncludeAttachments, request.IncludeSensitive);
                var built = await builder.BuildAsync(id, options, cancellationToken);
                if (!built.IsOk)
                {
                    return ApiResults.Problem(built);
                }

                var theme = ExportThemeEndpoints.ForRendering(await themes.LoadAsync(cancellationToken));
                return await SendAsync(() => renderer.Render(built.Value, theme), name => builder.AuditAsync(built.Value, name, cancellationToken), logs, "export", options.Format, id, response);
            })
            .WithTags("Exports")
            .Produces<Stream>(StatusCodes.Status200OK, "text/html", "application/pdf", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "text/markdown", "application/zip", "application/json")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status500InternalServerError)
            .WithName("ExportRecord")
            .WithSummary("Exports a system or component as a file: html (one stand-alone file), pdf (printed pages), docx (Word), md (Markdown; a .zip with an attachments folder when attachments are included) or json (vitals.export/v1). Sensitive fields are secrets and certificates, metadata only; a secret's value is never exported. The file is an attachment named after the record and the day, never cached; the export is recorded in the audit log.");

        api.MapPost("/records/{id:guid}/export/on-call", async (Guid id, OnCallExportRequest request, OnCallBuilder builder, ExportThemeService themes, IOnCallRenderer renderer, ILoggerFactory logs, HttpResponse response, CancellationToken cancellationToken) =>
            {
                var errors = (request.Unknown ?? []).Keys.Select(name => new FieldError(name, OnCallUnknownOptionMessage)).ToList();
                var format = ExportFormats.Parse(request.Format);
                if (format is not { } chosen || !OnCallRenderer.Formats.Contains(chosen))
                {
                    errors.Insert(0, new FieldError("format", $"Choose a format: {string.Join(", ", OnCallRenderer.Formats.Select(ExportFormats.Name))}."));
                }

                if (errors.Count > 0)
                {
                    return ApiResults.ValidationProblem(errors);
                }

                var built = await builder.BuildAsync(id, format!.Value, cancellationToken);
                if (!built.IsOk)
                {
                    return ApiResults.Problem(built);
                }

                var theme = ExportThemeEndpoints.ForRendering(await themes.LoadAsync(cancellationToken));
                return await SendAsync(() => renderer.Render(built.Value, theme), name => builder.AuditAsync(built.Value, name, cancellationToken), logs, "on-call summary", format.Value, id, response);
            })
            .WithTags("Exports")
            .Produces<Stream>(StatusCodes.Status200OK, "text/html", "application/pdf", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "text/markdown")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status500InternalServerError)
            .WithName("ExportOnCallSummary")
            .WithSummary("Exports a system's or component's on-call summary, one printed page: who to call, the production URL and servers, the three newest problems with their fixes, what expires within 30 days, and for a database server or database where to connect and who needs it. html, pdf, docx or md. Lists are cut to fit the page (\"and N more in VITALS\"); no secret details beyond the names and dates of what expires. The file is an attachment, never cached; the export is recorded in the audit log.");

        api.MapGet("/exports/schema/v1", () => TypedResults.Text(JsonExporter.Schema, SchemaContentType))
            .WithTags("Exports")
            .Produces<string>(StatusCodes.Status200OK, SchemaContentType)
            .WithName("GetExportSchema")
            .WithSummary("The JSON Schema (draft-07) of the JSON export, vitals.export/v1.");

        return api;
    }

    /// <summary>
    /// Makes the file and sends it, for both exports: a file that can't be made is logged and answered with a 500 whose
    /// title says to try again, and isn't audited; a file that is made is audited, then sent as an attachment that no
    /// browser or proxy keeps a copy of (it was made for the person who asked, from the record as it is now).
    /// </summary>
    private static async Task<IResult> SendAsync(Func<RenderedExport> render, Func<string, Task> audit, ILoggerFactory logs, string what, ExportFormat format, Guid id, HttpResponse response)
    {
        RenderedExport file;
        try
        {
            file = render();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logs.CreateLogger(typeof(ExportEndpoints).FullName!).LogError(ex, "The {Format} {Export} of record {RecordId} could not be made.", ExportFormats.Name(format), what, id);
            return TypedResults.Problem(statusCode: StatusCodes.Status500InternalServerError, title: RenderFailedTitle);
        }

        await audit(file.FileName);
        response.Headers.CacheControl = "no-store";
        response.Headers["Cross-Origin-Resource-Policy"] = "same-origin";
        return TypedResults.File(file.Content, file.ContentType, file.FileName);
    }
}
