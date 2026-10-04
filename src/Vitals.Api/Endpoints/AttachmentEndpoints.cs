using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Vitals.Api.Auth;
using Vitals.Api.Contracts;
using Vitals.Api.Hosting;
using Vitals.Api.Http;
using Vitals.Data.Attachments;

namespace Vitals.Api.Endpoints;

/// <summary>
/// Attachments (spec 4.5, 5). An upload is one multipart part named <c>file</c>; its body limit is
/// Storage:MaxAttachmentBytes (plus room for the multipart framing), not the API's 4 MB. Downloads are never sniffed
/// (<c>X-Content-Type-Options: nosniff</c>), run nothing (a sandboxing Content-Security-Policy), are never stored by a
/// cache (<c>no-store</c>) and are attachments, except PNG, JPEG, GIF and WebP images, which are inline so records can
/// show them.
/// </summary>
public static class AttachmentEndpoints
{
    /// <summary>Room for the multipart boundaries and the part's headers around the file.</summary>
    public const long MultipartAllowanceBytes = 64 * 1024;

    /// <summary>A downloaded file can load nothing, run nothing and is treated as a unique origin.</summary>
    public const string ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; sandbox";

    public static RouteGroupBuilder MapAttachmentEndpoints(this RouteGroupBuilder api)
    {
        // While the build writes the OpenAPI document, the defaults stand in: a build machine's settings must not fail it.
        var storage = BuildTimeDocument.IsGenerating
            ? new StorageOptions()
            : ((IEndpointRouteBuilder)api).ServiceProvider.GetRequiredService<IOptions<StorageOptions>>().Value;
        var uploadLimit = storage.MaxAttachmentBytes + MultipartAllowanceBytes;

        var ofRecord = api.MapGroup("/records/{recordId:guid}/attachments").WithTags("Attachments");

        ofRecord.MapGet("", async (Guid recordId, AttachmentService service, CancellationToken cancellationToken) =>
                ApiResults.Ok(await service.ListAsync(recordId, cancellationToken), list => list.Select(AttachmentResponse.From).ToList()))
            .Produces<List<AttachmentResponse>>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("ListAttachments")
            .WithSummary("A record's attachments, newest first.");

        ofRecord.MapPost("", async (Guid recordId, IFormFile? file, AttachmentService service, CancellationToken cancellationToken) =>
            {
                await using var content = file?.OpenReadStream();
                return ApiResults.Created(
                    await service.UploadAsync(recordId, file?.FileName, content, cancellationToken),
                    AttachmentResponse.From,
                    attachment => $"/api/v1/attachments/{attachment.Id}");
            })
            .RequireAuthorization(Policies.CanEdit)

            // The framework would check the antiforgery token again for a form, and fail without its own middleware.
            // UseVitalsAntiforgery has already checked it, as for every POST under /api/v1, before the form is read.
            .DisableAntiforgery()
            .WithMetadata(new BodySizeLimit(uploadLimit, $"The file is larger than the limit of {storage.MaxSizeText}."))
            .WithFormOptions(multipartBodyLengthLimit: uploadLimit)
            .Produces<AttachmentResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType)
            .WithName("UploadAttachment")
            .WithSummary($"Attaches a file to the record: one multipart part named file. Allowed by default: {string.Join(", ", StorageOptions.DefaultExtensions)}; the content must match the extension. The size limit is Storage:MaxAttachmentBytes (25 MB by default).");

        var attachments = api.MapGroup("/attachments").WithTags("Attachments");

        attachments.MapGet("/{id:guid}", async (Guid id, AttachmentService service, HttpResponse response, CancellationToken cancellationToken) =>
            {
                var opened = await service.OpenAsync(id, cancellationToken);
                if (!opened.IsOk)
                {
                    return ApiResults.Problem(opened);
                }

                var attachment = opened.Value.Attachment;
                var disposition = new ContentDispositionHeaderValue(attachment.Inline ? "inline" : "attachment");
                disposition.SetHttpFileName(attachment.FileName);
                response.Headers.ContentDisposition = disposition.ToString();
                response.Headers.XContentTypeOptions = "nosniff";
                response.Headers.ContentSecurityPolicy = ContentSecurityPolicy;

                // Attachments are only for signed-in readers: no browser or proxy keeps a copy.
                response.Headers.CacheControl = "no-store";
                return TypedResults.Stream(opened.Value.Content, attachment.ContentType);
            })
            .Produces<Stream>(StatusCodes.Status200OK, "application/octet-stream")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("DownloadAttachment")
            .WithSummary("The file, with the content type of its extension. Images (PNG, JPEG, GIF, WebP) are inline; everything else is a download.");

        attachments.MapDelete("/{id:guid}", async (Guid id, AttachmentService service, CancellationToken cancellationToken) =>
                ApiResults.NoContent(await service.DeleteAsync(id, cancellationToken)))
            .RequireAuthorization(Policies.CanEdit)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("DeleteAttachment")
            .WithSummary("Deletes an attachment and its file. Refused while the record uses it (in an attachment field or an image in rich text) and while the record is archived.");

        return api;
    }
}
